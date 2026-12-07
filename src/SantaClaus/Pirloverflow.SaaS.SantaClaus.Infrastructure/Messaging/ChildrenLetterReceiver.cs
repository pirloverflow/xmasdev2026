using System.Collections.Concurrent;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using Azure.Identity;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Consumer;
using Azure.Messaging.EventHubs.Processor;
using Azure.Storage.Blobs;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

public sealed class ChildrenLetterReceiver(
    IConfiguration configuration,
    IOptions<SantaClausOptions> options,
    ChildrenCloudEventReader reader,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IHostApplicationLifetime applicationLifetime,
    ILogger<ChildrenLetterReceiver> logger) : IHostedService, IAsyncDisposable, IChildrenIntakeStatus
{
    private static readonly TimeSpan CheckpointInterval = TimeSpan.FromSeconds(5);
    private readonly ConcurrentDictionary<string, PartitionProgress> _partitionProgress = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _activePartitions = new(StringComparer.Ordinal);
    private EventProcessorClient? _processor;

    public string? ActiveCheckpointContainerName { get; private set; }

    public bool IsRunning { get; private set; }

    public bool IsReady =>
        IsRunning
        && _activePartitions.Count > 0
        && !string.IsNullOrWhiteSpace(ActiveCheckpointContainerName);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var santaOptions = options.Value;
        var containerName = santaOptions.Intake.CheckpointContainerName;
        BlobContainerClient blobContainer;
        EventProcessorClient processor;
        if (santaOptions.UseLocalTransports == true)
        {
            var eventHubsConnectionString = configuration.GetConnectionString("children-letters");
            var storageConnectionString = configuration.GetConnectionString("checkpoints");
            if (string.IsNullOrWhiteSpace(eventHubsConnectionString)
                || string.IsNullOrWhiteSpace(storageConnectionString))
            {
                throw new InvalidOperationException(
                    "Local Santa intake requires Aspire connection strings for children-letters and checkpoints.");
            }

            blobContainer = new BlobContainerClient(storageConnectionString, containerName);
            processor = new EventProcessorClient(
                blobContainer,
                santaOptions.Intake.ConsumerGroupName,
                eventHubsConnectionString,
                santaOptions.Intake.EventHubName,
                CreateProcessorOptions());
        }
        else
        {
            var credential = new DefaultAzureCredential();
            var checkpointUri = new Uri(santaOptions.Intake.CheckpointContainerUri!, UriKind.Absolute);
            blobContainer = new BlobContainerClient(checkpointUri, credential);
            processor = new EventProcessorClient(
                blobContainer,
                santaOptions.Intake.ConsumerGroupName,
                santaOptions.EventHubsNamespace!,
                santaOptions.Intake.EventHubName,
                credential,
                CreateProcessorOptions());
        }

        await blobContainer.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        _processor = processor;
        ActiveCheckpointContainerName = containerName;
        _processor.PartitionInitializingAsync += InitializePartitionAsync;
        _processor.PartitionClosingAsync += ClosePartitionAsync;
        _processor.ProcessEventAsync += ProcessEventAsync;
        _processor.ProcessErrorAsync += ProcessErrorAsync;
        await _processor.StartProcessingAsync(cancellationToken);
        IsRunning = true;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is null)
        {
            return;
        }

        await _processor.StopProcessingAsync(cancellationToken);
        IsRunning = false;
        _activePartitions.Clear();
    }

    public ValueTask DisposeAsync()
    {
        if (_processor is not null)
        {
            _processor.PartitionInitializingAsync -= InitializePartitionAsync;
            _processor.PartitionClosingAsync -= ClosePartitionAsync;
            _processor.ProcessEventAsync -= ProcessEventAsync;
            _processor.ProcessErrorAsync -= ProcessErrorAsync;
            _processor = null;
        }

        return ValueTask.CompletedTask;
    }

    private static EventProcessorClientOptions CreateProcessorOptions() => new()
    {
        Identifier = $"santaclaus-{Environment.MachineName}-{Guid.NewGuid():N}"
    };

    private async Task ProcessEventAsync(ProcessEventArgs args)
    {
        if (args.Data is null)
        {
            return;
        }

        var body = args.Data.EventBody.ToArray();
        try
        {
            await ProcessPayloadAsync(args, body);
            await CheckpointIfDueAsync(args);
        }
        catch (OperationCanceledException) when (args.CancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            IsRunning = false;
            logger.LogCritical(
                "Santa intake processor failed with {FailureType}; stopping the host to preserve the uncheckpointed event.",
                exception.GetType().Name);
            applicationLifetime.StopApplication();
            throw;
        }
    }

    private async Task ProcessPayloadAsync(ProcessEventArgs args, byte[] body)
    {
        var receiveTime = timeProvider.GetUtcNow();
        ParsedChildrenLetter? parsed = null;
        ChildrenCloudEventException? invalid = null;
        try
        {
            parsed = reader.Read(body);
        }
        catch (ChildrenCloudEventException exception)
        {
            invalid = exception;
        }

        if (invalid is not null)
        {
            var poison = CreateQuarantine(body, invalid.SafeErrorCode, args, receiveTime);
            await RetrySqlUntilCommittedAsync(
                async cancellationToken =>
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var store = scope.ServiceProvider.GetRequiredService<IIntakeStore>();
                    await store.RecordQuarantineAsync(poison, cancellationToken);
                },
                args.CancellationToken);
            return;
        }

        var registration = parsed!.Registration;
        var received = new ReceivedRegistration(
            parsed.EventId,
            parsed.OccurredAtUtc,
            receiveTime,
            registration.LetterId,
            registration.RequestId,
            registration.ChildReference,
            registration.ChildName,
            registration.ChildEmail,
            registration.OriginalText,
            registration.Wishes.Select(wish => new ReceivedWish(
                wish.WishId,
                wish.Ordinal,
                wish.OriginalText,
                wish.OriginalQuantityText)).ToArray(),
            parsed.RegistrationHash,
            parsed.PayloadHash,
            parsed.TraceParent,
            parsed.TraceState,
            "EventHubs",
            options.Value.EventHubsNamespace,
            options.Value.Intake.EventHubName,
            args.Partition.PartitionId,
            args.Data.SequenceNumber,
            parsed.RegistrationVersion,
            parsed.EventType);

        var result = IntakeReceiptResult.Received;
        await RetrySqlUntilCommittedAsync(
            async cancellationToken =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ReceiveLetterHandler>();
                result = await handler.HandleAsync(received, cancellationToken);
            },
            args.CancellationToken);
        if (result == IntakeReceiptResult.Conflict)
        {
            var conflict = CreateQuarantine(body, "registration_conflict", args, receiveTime);
            await RetrySqlUntilCommittedAsync(
                async cancellationToken =>
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var store = scope.ServiceProvider.GetRequiredService<IIntakeStore>();
                    await store.RecordQuarantineAsync(conflict, cancellationToken);
                },
                args.CancellationToken);
        }
    }

    private async Task RetrySqlUntilCommittedAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken)
    {
        var attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await action(cancellationToken);
                return;
            }
            catch (Exception exception) when (IsTransientSqlFailure(exception))
            {
                attempt++;
                var cappedMilliseconds = Math.Min(5000, 100 * Math.Pow(2, Math.Min(attempt - 1, 6)));
                var jitter = RandomNumberGenerator.GetInt32(50, 251);
                await Task.Delay(TimeSpan.FromMilliseconds(cappedMilliseconds + jitter), cancellationToken);
            }
        }
    }

    private static bool IsTransientSqlFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            if (current is SqlException { IsTransient: true } or TimeoutException)
            {
                return true;
            }

            if (current is not DbException && current.InnerException is null)
            {
                break;
            }
        }

        return false;
    }

    private QuarantineObservation CreateQuarantine(
        byte[] body,
        string safeErrorCode,
        ProcessEventArgs args,
        DateTimeOffset receiveTime) =>
        new(
            Guid.NewGuid(),
            body,
            Convert.ToHexString(SHA256.HashData(body)),
            safeErrorCode,
            receiveTime,
            options.Value.EventHubsNamespace,
            options.Value.Intake.EventHubName,
            args.Partition.PartitionId,
            args.Data?.SequenceNumber,
            JsonSerializer.Serialize(new
            {
                partitionId = args.Partition.PartitionId,
                sequenceNumber = args.Data?.SequenceNumber,
                offset = args.Data?.OffsetString
            }));

    private async Task CheckpointIfDueAsync(ProcessEventArgs args)
    {
        var now = timeProvider.GetUtcNow();
        var progress = _partitionProgress.GetOrAdd(
            args.Partition.PartitionId,
            _ => new PartitionProgress(now));
        progress.HandledCount++;
        if (progress.HandledCount >= 100 || now - progress.LastCheckpointAtUtc >= CheckpointInterval)
        {
            await args.UpdateCheckpointAsync(args.CancellationToken);
            progress.HandledCount = 0;
            progress.LastCheckpointAtUtc = now;
        }
    }

    private Task ProcessErrorAsync(ProcessErrorEventArgs args)
    {
        IsRunning = false;
        logger.LogCritical(
            "Santa intake processor reported {FailureType} during {Operation}; stopping the host.",
            args.Exception.GetType().Name,
            args.Operation);
        applicationLifetime.StopApplication();
        return Task.CompletedTask;
    }

    private Task InitializePartitionAsync(PartitionInitializingEventArgs args)
    {
        args.DefaultStartingPosition = EventPosition.Earliest;
        _activePartitions.TryAdd(args.PartitionId, 0);
        return Task.CompletedTask;
    }

    private Task ClosePartitionAsync(PartitionClosingEventArgs args)
    {
        _activePartitions.TryRemove(args.PartitionId, out _);
        _partitionProgress.TryRemove(args.PartitionId, out _);
        return Task.CompletedTask;
    }

    private sealed class PartitionProgress(DateTimeOffset lastCheckpointAtUtc)
    {
        public int HandledCount { get; set; }

        public DateTimeOffset LastCheckpointAtUtc { get; set; } = lastCheckpointAtUtc;
    }
}
