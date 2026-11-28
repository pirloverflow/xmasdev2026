using Azure.Core;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Processor;
using Azure.Storage.Blobs;
using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

public sealed class ChildrenStreamingAdapterService : BackgroundService
{
    private readonly ChildrenStreamingAdapterOptions _options;
    private readonly TokenCredential _credential;
    private readonly IApplicationEventForwarder _forwarder;
    private readonly ILogger<ChildrenStreamingAdapterService> _logger;
    private readonly ConcurrentDictionary<string, PartitionState> _partitions = new(StringComparer.Ordinal);
    private EventProcessorClient? _processor;

    public ChildrenStreamingAdapterService(
        IOptions<ChildrenStreamingAdapterOptions> options,
        TokenCredential credential,
        IApplicationEventForwarder forwarder,
        ILogger<ChildrenStreamingAdapterService> logger)
    {
        _options = options.Value;
        _credential = credential;
        _forwarder = forwarder;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var checkpointUri = new Uri(_options.CheckpointContainerUri!, UriKind.Absolute);
        var checkpointContainer = new BlobContainerClient(checkpointUri, _credential);
        await checkpointContainer.GetPropertiesAsync(cancellationToken: stoppingToken);

        _processor = new EventProcessorClient(
            checkpointContainer,
            _options.ConsumerGroup,
            _options.SourceNamespace,
            _options.SourceHub,
            _credential);
        _processor.PartitionInitializingAsync += InitializePartitionAsync;
        _processor.PartitionClosingAsync += ClosePartitionAsync;
        _processor.ProcessEventAsync += ProcessEventAsync;
        _processor.ProcessErrorAsync += ProcessErrorAsync;

        try
        {
            await _processor.StartProcessingAsync(stoppingToken);
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            await _processor.StopProcessingAsync(CancellationToken.None);
            _processor.PartitionInitializingAsync -= InitializePartitionAsync;
            _processor.PartitionClosingAsync -= ClosePartitionAsync;
            _processor.ProcessEventAsync -= ProcessEventAsync;
            _processor.ProcessErrorAsync -= ProcessErrorAsync;
            _processor = null;
            _partitions.Clear();
        }
    }

    private Task InitializePartitionAsync(PartitionInitializingEventArgs args)
    {
        _partitions.TryRemove(args.PartitionId, out _);
        return Task.CompletedTask;
    }

    private Task ClosePartitionAsync(PartitionClosingEventArgs args)
    {
        _partitions.TryRemove(args.PartitionId, out _);
        return Task.CompletedTask;
    }

    private async Task ProcessEventAsync(ProcessEventArgs args)
    {
        if (args.Data is null)
        {
            return;
        }

        var partitionId = args.Partition.PartitionId;
        var state = _partitions.GetOrAdd(
            partitionId,
            _ => new PartitionState(_options, _forwarder));
        var sequenceNumber = args.Data.SequenceNumber;

        try
        {
            var segment = CesChangeEventReassembler.Parse(
                args.Data.EventBody.ToMemory(),
                sequenceNumber);
            await state.Coordinator.ProcessAsync(
                segment,
                args.UpdateCheckpointAsync,
                args.CancellationToken);
        }
        catch (OperationCanceledException) when (args.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                "Children streaming adapter blocked partition {PartitionId}; safe error code {ErrorCode}.",
                partitionId,
                exception.GetType().Name);
            throw;
        }
    }

    private Task ProcessErrorAsync(ProcessErrorEventArgs args)
    {
        _logger.LogError(
            "Children streaming adapter encountered a processor error on partition {PartitionId}; safe error code {ErrorCode}.",
            args.PartitionId,
            args.Exception.GetType().Name);
        return Task.CompletedTask;
    }

    private sealed class PartitionState
    {
        public PartitionState(
            ChildrenStreamingAdapterOptions options,
            IApplicationEventForwarder forwarder)
        {
            Coordinator = new CesPartitionForwardingCoordinator(
                new CesChangeEventReassembler(
                    options.MaximumIncompleteGroups,
                    options.MaximumBufferedBytes,
                    TimeSpan.FromSeconds(options.ReassemblyTimeoutSeconds)),
                new CesApplicationEventReader(options.SourceDatabaseName!),
                new PartitionForwardingProgress(),
                forwarder);
        }

        public CesPartitionForwardingCoordinator Coordinator { get; }
    }
}
