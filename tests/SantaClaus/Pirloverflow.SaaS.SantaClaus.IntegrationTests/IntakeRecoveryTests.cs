using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Processor;
using Azure.Messaging.EventHubs.Primitives;
using Azure.Messaging.EventHubs.Producer;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;
using Pirloverflow.SaaS.SantaClaus.Infrastructure;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Configuration;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.SantaClaus.IntegrationTests;

public sealed class IntakeRecoveryTests(SqlServerIntakeFixture fixture) : IClassFixture<SqlServerIntakeFixture>
{
    private readonly LetterCaseStore _store = fixture.CreateStore();

    [IntakeSqlFact]
    [Trait("ExecutionMode", "SqlServer2025")]
    public async Task Redelivery_after_committed_receipt_keeps_one_case_and_one_durable_job()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var registration = CreateRegistration();

        Assert.Equal(IntakeReceiptResult.Received, await _store.ReceiveAsync(registration, CancellationToken.None));
        Assert.Equal(IntakeReceiptResult.Duplicate, await _store.ReceiveAsync(registration, CancellationToken.None));

        await using var context = fixture.CreateDbContext();
        Assert.Equal(1, await context.Letters.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(1, await context.Wishes.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(1, await context.Inbox.CountAsync(item => item.EventId == registration.EventId));
        Assert.Equal(1, await context.EvaluationJobs.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(1, await context.Outbox.CountAsync(item => item.LetterId == registration.LetterId));
    }

    [IntakeSqlFact]
    [Trait("ExecutionMode", "SqlServer2025")]
    public async Task Semantic_duplicate_with_a_new_event_id_adds_receipt_without_a_second_case_or_job()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var original = CreateRegistration();
        var republication = original with
        {
            EventId = Guid.NewGuid(),
            PayloadHash = "republished-payload-hash",
            PartitionId = "replay-partition",
            SequenceNumber = 9001
        };

        Assert.Equal(IntakeReceiptResult.Received, await _store.ReceiveAsync(original, CancellationToken.None));
        Assert.Equal(IntakeReceiptResult.Duplicate, await _store.ReceiveAsync(republication, CancellationToken.None));

        await using var context = fixture.CreateDbContext();
        Assert.Equal(1, await context.Letters.CountAsync(item => item.LetterId == original.LetterId));
        Assert.Equal(1, await context.EvaluationJobs.CountAsync(item => item.LetterId == original.LetterId));
        Assert.Equal(
            2,
            await context.Inbox.CountAsync(item => item.LetterId == original.LetterId));
    }

    [IntakeSqlFact]
    [Trait("ExecutionMode", "SqlServer2025")]
    public async Task Reused_event_id_with_different_payload_and_changed_original_are_conflicts()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var original = CreateRegistration();
        Assert.Equal(IntakeReceiptResult.Received, await _store.ReceiveAsync(original, CancellationToken.None));

        var changedPayload = original with { PayloadHash = "different-payload-hash" };
        Assert.Equal(IntakeReceiptResult.Conflict, await _store.ReceiveAsync(changedPayload, CancellationToken.None));

        var changedOriginal = original with
        {
            EventId = Guid.NewGuid(),
            PayloadHash = "new-event-payload-hash",
            RegistrationHash = "different-registration-hash",
            OriginalText = "Changed source original"
        };
        Assert.Equal(IntakeReceiptResult.Conflict, await _store.ReceiveAsync(changedOriginal, CancellationToken.None));

        await using var context = fixture.CreateDbContext();
        Assert.Equal(1, await context.Letters.CountAsync(item => item.LetterId == original.LetterId));
        Assert.Equal(1, await context.Inbox.CountAsync(item => item.LetterId == original.LetterId));
        Assert.Equal(
            original.OriginalText,
            await context.Letters
                .Where(item => item.LetterId == original.LetterId)
                .Select(item => item.OriginalText)
                .SingleAsync());
    }

    [IntakeSqlFact]
    [Trait("ExecutionMode", "SqlServer2025")]
    public async Task Failed_owned_wish_insert_rolls_back_the_case_receipt_job_and_outbox()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var registration = CreateRegistration() with
        {
            Wishes =
            [
                new ReceivedWish(Guid.NewGuid(), 0, "A telescope", "2"),
                new ReceivedWish(Guid.NewGuid(), 0, "A second wish", null)
            ]
        };

        await Assert.ThrowsAsync<DbUpdateException>(
            () => _store.ReceiveAsync(registration, CancellationToken.None));

        await using var context = fixture.CreateDbContext();
        Assert.False(await context.Letters.AnyAsync(item => item.LetterId == registration.LetterId));
        Assert.False(await context.Inbox.AnyAsync(item => item.EventId == registration.EventId));
        Assert.False(await context.Wishes.AnyAsync(item => item.LetterId == registration.LetterId));
        Assert.False(await context.EvaluationJobs.AnyAsync(item => item.LetterId == registration.LetterId));
        Assert.False(await context.Outbox.AnyAsync(item => item.LetterId == registration.LetterId));
    }

    [IntakeSqlFact]
    [Trait("ExecutionMode", "SqlServer2025")]
    public async Task Quarantine_retry_reuses_one_observation_id_but_payloads_at_reused_coordinates_remain_distinct()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var first = CreateQuarantineObservation(
            Guid.NewGuid(),
            [0x7B, 0x22, 0x78, 0x22, 0x3A, 0x31, 0x7D]);
        var second = CreateQuarantineObservation(
            Guid.NewGuid(),
            [0x7B, 0x22, 0x78, 0x22, 0x3A, 0x32, 0x7D]);
        var third = CreateQuarantineObservation(Guid.NewGuid(), first.OriginalBytes.ToArray());

        await _store.RecordQuarantineAsync(first, CancellationToken.None);
        await _store.RecordQuarantineAsync(first, CancellationToken.None);
        await _store.RecordQuarantineAsync(second, CancellationToken.None);
        await _store.RecordQuarantineAsync(third, CancellationToken.None);

        await using var context = fixture.CreateDbContext();
        var observations = await context.Quarantine
            .AsNoTracking()
            .Where(item => item.PartitionId == first.PartitionId && item.SequenceNumber == first.SequenceNumber)
            .OrderBy(item => item.PayloadHash)
            .ToListAsync();

        Assert.Equal(3, observations.Count);
        Assert.Equal(2, observations.Select(item => item.PayloadHash).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(observations, item => item.QuarantineId == first.QuarantineId
            && item.OriginalBytes.AsSpan().SequenceEqual(first.OriginalBytes.Span));
        Assert.Contains(observations, item => item.QuarantineId == second.QuarantineId
            && item.OriginalBytes.AsSpan().SequenceEqual(second.OriginalBytes.Span));
        Assert.Contains(observations, item => item.QuarantineId == third.QuarantineId
            && item.OriginalBytes.AsSpan().SequenceEqual(third.OriginalBytes.Span));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.RecordQuarantineAsync(
                first with
                {
                    OriginalBytes = new byte[] { 0x00, 0x01 },
                    PayloadHash = "mismatched-retry-evidence"
                },
                CancellationToken.None));
    }

    [IntakeSqlFact]
    [Trait("ExecutionMode", "SqlServer2025")]
    public async Task Cancellation_before_sql_commit_does_not_create_receipt_or_quarantine()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var registration = CreateRegistration();
        var observation = CreateQuarantineObservation(Guid.NewGuid(), [0x00, 0xFF, 0x10]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _store.ReceiveAsync(registration, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _store.RecordQuarantineAsync(observation, cancellation.Token));

        await using var context = fixture.CreateDbContext();
        Assert.False(await context.Letters.AnyAsync(item => item.LetterId == registration.LetterId));
        Assert.False(await context.Inbox.AnyAsync(item => item.EventId == registration.EventId));
        Assert.False(await context.Quarantine.AnyAsync(item => item.QuarantineId == observation.QuarantineId));
    }

    [IntakeTransportFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalTransports")]
    public async Task Event_hub_replay_after_checkpointed_restart_preserves_case_and_poison_evidence()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var containerName = fixture.TransportCheckpointContainerName;
        var hubName = fixture.EventHubName;
        var partitionId = fixture.PartitionId;
        var shared = CreateWireRegistration();
        var firstEventId = Guid.NewGuid();
        var secondEventId = Guid.NewGuid();
        var finalEventId = Guid.NewGuid();
        var poison = Encoding.UTF8.GetBytes("{malformed");
        await using var producer = new EventHubProducerClient(fixture.EventHubsConnectionString, hubName);

        var host = fixture.CreateReceiverHost(containerName);
        try
        {
            await host.StartAsync();
            await SendAsync(producer, partitionId, CreateWireEvent(shared, firstEventId));
            await WaitForInboxAsync(firstEventId);

            await Task.Delay(TimeSpan.FromSeconds(5.5));
            await SendAsync(producer, partitionId, CreateWireEvent(shared, secondEventId));
            await SendAsync(producer, partitionId, poison);
            await WaitForInboxAsync(secondEventId);
            await WaitForQuarantineAsync(poison);

            await Task.Delay(TimeSpan.FromSeconds(5.5));
            await SendAsync(producer, partitionId, CreateWireEvent(shared, finalEventId));
            await WaitForInboxAsync(finalEventId);
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(host);
        }

        var poisonHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(poison));
        var beforeRestart = await ReadTransportCountsAsync(shared.LetterId, poisonHash);
        Assert.Equal(3, beforeRestart.InboxCount);
        Assert.Equal(1, beforeRestart.CaseCount);
        Assert.Equal(1, beforeRestart.JobCount);
        Assert.Equal(1, beforeRestart.QuarantineCount);

        var restartedHost = fixture.CreateReceiverHost(containerName);
        try
        {
            await restartedHost.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(restartedHost);
        }

        var afterRestart = await ReadTransportCountsAsync(shared.LetterId, poisonHash);
        Assert.Equal(beforeRestart, afterRestart);
    }

    [IntakeTransportFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalTransports")]
    public async Task Injected_transient_sql_and_quarantine_write_failures_retry_with_stable_callback_evidence()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var containerName = fixture.TransportCheckpointContainerName;
        var registration = CreateWireRegistration();
        var eventId = Guid.NewGuid();
        var triggerEventId = Guid.NewGuid();
        var poison = Encoding.UTF8.GetBytes("{transient-poison");
        var poisonHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(poison));
        var faultingStore = new TimeoutOnceIntakeStore(fixture.CreateStore(), eventId);
        await using var producer = new EventHubProducerClient(fixture.EventHubsConnectionString, fixture.EventHubName);

        var host = fixture.CreateReceiverHost(containerName, faultingStore);
        try
        {
            await host.StartAsync();
            await SendAsync(producer, fixture.PartitionId, CreateWireEvent(registration, eventId));
            await SendAsync(producer, fixture.PartitionId, poison);
            await WaitForInboxAsync(eventId);
            await WaitForQuarantineAsync(poison);
            await Task.Delay(TimeSpan.FromSeconds(5.5));
            await SendAsync(producer, fixture.PartitionId, CreateWireEvent(registration, triggerEventId));
            await WaitForInboxAsync(triggerEventId);
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(host);
        }

        Assert.Equal(new[] { eventId, eventId }, faultingStore.ReceiveAttempts);
        Assert.Equal(2, faultingStore.QuarantineAttempts.Count);
        Assert.Equal(faultingStore.QuarantineAttempts[0], faultingStore.QuarantineAttempts[1]);

        await using var context = fixture.CreateDbContext();
        Assert.Equal(1, await context.Letters.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(1, await context.EvaluationJobs.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(2, await context.Inbox.CountAsync(item => item.LetterId == registration.LetterId));
        var quarantine = await context.Quarantine.SingleAsync(item => item.PayloadHash == poisonHash);
        Assert.Equal(faultingStore.QuarantineAttempts[0], quarantine.QuarantineId);
        Assert.Equal(poison, quarantine.OriginalBytes);
    }

    [IntakeTransportFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalTransports")]
    public async Task Commit_before_checkpoint_redelivery_after_restart_keeps_one_durable_case()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var containerName = fixture.TransportCheckpointContainerName;
        var storage = new BlobContainerClient(fixture.StorageConnectionString, containerName);
        var registration = CreateWireRegistration();
        var firstEventId = Guid.NewGuid();
        var secondEventId = Guid.NewGuid();
        await using var producer = new EventHubProducerClient(fixture.EventHubsConnectionString, fixture.EventHubName);
        await storage.CreateIfNotExistsAsync();
        var checkpointStore = new BlobCheckpointStore(storage);
        var checkpointBeforeFirstCommit = await checkpointStore.GetCheckpointAsync(
            RuntimeNamespace(fixture.EventHubsConnectionString),
            fixture.EventHubName,
            fixture.ConsumerGroupName,
            fixture.PartitionId,
            CancellationToken.None);

        var firstHost = fixture.CreateReceiverHost(containerName);
        try
        {
            await firstHost.StartAsync();
            await SendAsync(producer, fixture.PartitionId, CreateWireEvent(registration, firstEventId));
            await WaitForInboxAsync(firstEventId);
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(firstHost);
        }

        var checkpointAfterFirstCommit = await checkpointStore.GetCheckpointAsync(
            RuntimeNamespace(fixture.EventHubsConnectionString),
            fixture.EventHubName,
            fixture.ConsumerGroupName,
            fixture.PartitionId,
            CancellationToken.None);
        Assert.Equal(
            checkpointBeforeFirstCommit?.StartingPosition,
            checkpointAfterFirstCommit?.StartingPosition);

        var replayHost = fixture.CreateReceiverHost(containerName);
        try
        {
            await replayHost.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(5.5));
            await SendAsync(producer, fixture.PartitionId, CreateWireEvent(registration, secondEventId));
            await WaitForInboxAsync(secondEventId);
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(replayHost);
        }

        var checkpointAfterRedelivery = await checkpointStore.GetCheckpointAsync(
            RuntimeNamespace(fixture.EventHubsConnectionString),
            fixture.EventHubName,
            fixture.ConsumerGroupName,
            fixture.PartitionId,
            CancellationToken.None);
        Assert.NotNull(checkpointAfterRedelivery);
        Assert.NotEqual(
            checkpointBeforeFirstCommit?.StartingPosition,
            checkpointAfterRedelivery?.StartingPosition);
        await using var context = fixture.CreateDbContext();
        Assert.Equal(1, await context.Letters.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(1, await context.EvaluationJobs.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(2, await context.Inbox.CountAsync(item => item.LetterId == registration.LetterId));
    }

    [IntakeTransportFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalTransports")]
    public async Task Later_valid_event_cannot_advance_checkpoint_while_earlier_callback_is_blocked()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var containerName = fixture.TransportCheckpointContainerName;
        var registration = CreateWireRegistration();
        var firstEventId = Guid.NewGuid();
        var secondEventId = Guid.NewGuid();
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockingStore = new BlockingIntakeStore(fixture.CreateStore(), firstEventId, entered, release);
        var storage = new BlobContainerClient(fixture.StorageConnectionString, containerName);
        await storage.CreateIfNotExistsAsync();
        await using var producer = new EventHubProducerClient(fixture.EventHubsConnectionString, fixture.EventHubName);

        var host = fixture.CreateReceiverHost(containerName, blockingStore);
        var store = new BlobCheckpointStore(storage);
        var checkpointBefore = await store.GetCheckpointAsync(
            RuntimeNamespace(fixture.EventHubsConnectionString),
            fixture.EventHubName,
            fixture.ConsumerGroupName,
            fixture.PartitionId,
            CancellationToken.None);
        try
        {
            await host.StartAsync();
            await SendAsync(producer, fixture.PartitionId, CreateWireEvent(registration, firstEventId));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await Task.Delay(TimeSpan.FromSeconds(5.5));
            await SendAsync(producer, fixture.PartitionId, CreateWireEvent(registration, secondEventId));
            await Task.Delay(TimeSpan.FromSeconds(1));

            var checkpointWhileBlocked = await store.GetCheckpointAsync(
                RuntimeNamespace(fixture.EventHubsConnectionString),
                fixture.EventHubName,
                fixture.ConsumerGroupName,
                fixture.PartitionId,
                CancellationToken.None);
            Assert.Equal(
                checkpointBefore?.StartingPosition,
                checkpointWhileBlocked?.StartingPosition);
            await using var context = fixture.CreateDbContext();
            Assert.False(await context.Inbox.AnyAsync(item => item.EventId == firstEventId));
            Assert.False(await context.Inbox.AnyAsync(item => item.EventId == secondEventId));
            release.TrySetResult(true);
            await WaitForInboxAsync(firstEventId);
            await WaitForInboxAsync(secondEventId);
        }
        finally
        {
            release.TrySetResult(true);
            await fixture.StopAndDisposeReceiverHostAsync(host);
        }

        await using var verify = fixture.CreateDbContext();
        Assert.Equal(1, await verify.Letters.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(1, await verify.EvaluationJobs.CountAsync(item => item.LetterId == registration.LetterId));
        Assert.Equal(2, await verify.Inbox.CountAsync(item => item.LetterId == registration.LetterId));
    }

    private static ReceivedRegistration CreateRegistration()
    {
        var letterId = Guid.NewGuid();
        return new ReceivedRegistration(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            letterId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            2026,
            "Test child",
            "child@example.test",
            "Original letter text",
            [new ReceivedWish(Guid.NewGuid(), 1, "A telescope", "2")],
            $"registration-{Guid.NewGuid():N}",
            $"payload-{Guid.NewGuid():N}",
            null,
            null,
            "EventHubs",
            "integration-test-namespace",
            "children-letters",
            "0",
            42);
    }

    private static QuarantineObservation CreateQuarantineObservation(Guid id, byte[] originalBytes) =>
        new(
            id,
            originalBytes,
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(originalBytes)),
            "invalid_cloud_event",
            DateTimeOffset.UtcNow,
            "integration-test-namespace",
            "children-letters",
            "reused-partition",
            17,
            """{"partitionId":"reused-partition","sequenceNumber":17}""");

    internal static WireRegistration CreateWireRegistration() =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    internal static byte[] CreateWireEvent(WireRegistration registration, Guid eventId) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            specversion = "1.0",
            id = eventId,
            source = "urn:pirloverflow:saas:children",
            type = "children.letter-submitted.v2",
            subject = $"letters/{registration.LetterId:D}",
            time = DateTimeOffset.UtcNow,
            datacontenttype = "application/json",
            correlationid = registration.LetterId,
            causationid = registration.RequestId,
            data = new
            {
                letterId = registration.LetterId,
                requestId = registration.RequestId,
                childReference = registration.ChildReference,
                seasonYear = 2026,
                childName = "Test child",
                childEmail = "child@example.test",
                originalText = "Original letter text",
                wishes = new[]
                {
                    new
                    {
                        wishId = registration.WishId,
                        ordinal = 1,
                        originalText = "A telescope",
                        originalQuantityText = "2"
                    }
                }
            }
        });

    private static async Task SendAsync(EventHubProducerClient producer, string partitionId, byte[] payload)
    {
        using var batch = await producer.CreateBatchAsync(new CreateBatchOptions { PartitionId = partitionId });
        Assert.True(batch.TryAdd(new EventData(BinaryData.FromBytes(payload))));
        await producer.SendAsync(batch);
    }

    private static string RuntimeNamespace(string connectionString)
    {
        var endpointSetting = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .First(part => part.StartsWith("Endpoint=", StringComparison.OrdinalIgnoreCase));
        return new Uri(endpointSetting["Endpoint=".Length..], UriKind.Absolute).Authority.ToLowerInvariant();
    }

    private async Task WaitForInboxAsync(Guid eventId) =>
        await WaitUntilAsync(async () =>
        {
            await using var context = fixture.CreateDbContext();
            return await context.Inbox.AnyAsync(item => item.EventId == eventId);
        });

    private async Task WaitForQuarantineAsync(byte[] payload)
    {
        var payloadHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload));
        await WaitUntilAsync(async () =>
        {
            await using var context = fixture.CreateDbContext();
            return await context.Quarantine.AnyAsync(item => item.PayloadHash == payloadHash);
        });
    }

    private async Task<TransportCounts> ReadTransportCountsAsync(Guid letterId, string poisonHash)
    {
        await using var context = fixture.CreateDbContext();
        return new TransportCounts(
            await context.Inbox.CountAsync(item => item.LetterId == letterId),
            await context.Letters.CountAsync(item => item.LetterId == letterId),
            await context.EvaluationJobs.CountAsync(item => item.LetterId == letterId),
            await context.Quarantine.CountAsync(item => item.PayloadHash == poisonHash));
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (!await condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), timeout.Token);
        }
    }

    internal sealed record WireRegistration(
        Guid LetterId,
        Guid RequestId,
        Guid ChildReference,
        Guid WishId);

    private sealed record TransportCounts(int InboxCount, int CaseCount, int JobCount, int QuarantineCount);

    private sealed class TimeoutOnceIntakeStore(IIntakeStore inner, Guid targetEventId) : IIntakeStore
    {
        private readonly ConcurrentQueue<Guid> _receiveAttempts = new();
        private readonly ConcurrentQueue<Guid> _quarantineAttempts = new();
        private int _receiveFailureInjected;
        private int _quarantineFailureInjected;

        public IReadOnlyList<Guid> ReceiveAttempts => _receiveAttempts.ToArray();

        public IReadOnlyList<Guid> QuarantineAttempts => _quarantineAttempts.ToArray();

        public Task<IntakeReceiptResult> ReceiveAsync(
            ReceivedRegistration registration,
            CancellationToken cancellationToken)
        {
            if (registration.EventId == targetEventId)
            {
                _receiveAttempts.Enqueue(registration.EventId);
                if (Interlocked.Exchange(ref _receiveFailureInjected, 1) == 0)
                {
                    throw new TimeoutException("Injected transient SQL write timeout before commit.");
                }
            }

            return inner.ReceiveAsync(registration, cancellationToken);
        }

        public Task RecordQuarantineAsync(QuarantineObservation observation, CancellationToken cancellationToken)
        {
            _quarantineAttempts.Enqueue(observation.QuarantineId);
            if (Interlocked.Exchange(ref _quarantineFailureInjected, 1) == 0)
            {
                throw new TimeoutException("Injected transient quarantine write timeout before commit.");
            }

            return inner.RecordQuarantineAsync(observation, cancellationToken);
        }
    }

    private sealed class BlockingIntakeStore(
        IIntakeStore inner,
        Guid targetEventId,
        TaskCompletionSource<bool> entered,
        TaskCompletionSource<bool> release) : IIntakeStore
    {
        public async Task<IntakeReceiptResult> ReceiveAsync(
            ReceivedRegistration registration,
            CancellationToken cancellationToken)
        {
            if (registration.EventId == targetEventId)
            {
                entered.TrySetResult(true);
                await release.Task.WaitAsync(cancellationToken);
            }

            return await inner.ReceiveAsync(registration, cancellationToken);
        }

        public Task RecordQuarantineAsync(
            QuarantineObservation observation,
            CancellationToken cancellationToken) =>
            inner.RecordQuarantineAsync(observation, cancellationToken);
    }
}

public sealed class ChildrenReplaySqlIntegrationTests(SqlServerIntakeFixture fixture)
    : IClassFixture<SqlServerIntakeFixture>
{
    [ChildrenReplayFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalEventHubs")]
    public async Task Replay_manifest_is_frozen_and_repeated_or_conflicting_startup_does_not_reassign_cycles()
    {
        await fixture.ResetChildrenReplayDatabaseAsync();
        var fromUtc = DateTimeOffset.UtcNow.AddHours(-2);
        var exhausted = await SeedEventAsync(fixture, fromUtc.AddMinutes(2), "NeedsAttention", 2, 8);
        var previouslySent = await SeedEventAsync(fixture, fromUtc.AddMinutes(3), "Sent", 3, 4);
        var requestId = Guid.NewGuid();
        const string reason = "Controlled recovery integration case";

        var firstHost = fixture.CreateReplayCoordinatorHost(requestId, fromUtc, reason);
        try
        {
            await firstHost.StartAsync();
            await WaitForAssignedItemsAsync(requestId, expectedCount: 2);
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(firstHost);
        }

        var lateEvent = await SeedEventAsync(fixture, fromUtc.AddMinutes(4), "NeedsAttention", 1, 1);
        var originalState = await ReadReplayStateAsync(requestId);
        Assert.Equal(2, originalState.Items.Count);
        Assert.Equal(new[] { exhausted.EventId, previouslySent.EventId }.Order(), originalState.Items.Keys.Order());
        Assert.Equal(3, originalState.Deliveries[exhausted.EventId].RetryCycle);
        Assert.Equal(4, originalState.Deliveries[previouslySent.EventId].RetryCycle);
        Assert.Equal(8, originalState.Deliveries[exhausted.EventId].AttemptCount);
        Assert.Equal(4, originalState.Deliveries[previouslySent.EventId].AttemptCount);
        Assert.Equal(0, originalState.Deliveries[exhausted.EventId].CycleAttemptCount);
        Assert.Equal(0, originalState.Deliveries[previouslySent.EventId].CycleAttemptCount);

        var repeatedHost = fixture.CreateReplayCoordinatorHost(requestId, fromUtc, reason);
        try
        {
            await repeatedHost.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(repeatedHost);
        }

        var competingRequestHost = fixture.CreateReplayCoordinatorHost(
            Guid.NewGuid(),
            fromUtc,
            "A second active request for the same target");
        try
        {
            await competingRequestHost.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(competingRequestHost);
        }

        var changedIntentHost = fixture.CreateReplayCoordinatorHost(
            requestId,
            fromUtc,
            "Changed immutable request reason");
        try
        {
            await changedIntentHost.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(changedIntentHost);
        }

        var unsetSettingsHost = fixture.CreateReplayCoordinatorHost(null, null, null);
        try
        {
            await unsetSettingsHost.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(unsetSettingsHost);
        }

        var resumedState = await ReadReplayStateAsync(requestId);
        Assert.Equal(originalState.RequestCount, resumedState.RequestCount);
        Assert.Equal(2, resumedState.Items.Count);
        Assert.DoesNotContain(lateEvent.EventId, resumedState.Items.Keys);
        Assert.Equal(originalState.RequestHash, resumedState.RequestHash);
        Assert.Equal(reason, resumedState.Reason);
        Assert.Equal(originalState.Items.OrderBy(pair => pair.Key), resumedState.Items.OrderBy(pair => pair.Key));
        Assert.Equal(
            originalState.Deliveries.OrderBy(pair => pair.Key),
            resumedState.Deliveries.OrderBy(pair => pair.Key));
    }

    [ChildrenReplayFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalEventHubs")]
    public async Task Replay_waits_for_active_lease_then_assigns_one_new_cycle_without_resetting_lifetime_attempts()
    {
        await fixture.ResetChildrenReplayDatabaseAsync();
        var fromUtc = DateTimeOffset.UtcNow.AddHours(-1);
        var seed = await SeedEventAsync(
            fixture,
            fromUtc.AddMinutes(1),
            "Leased",
            retryCycle: 5,
            lifetimeAttempts: 7,
            leaseUntilUtc: DateTimeOffset.UtcNow.AddMinutes(2));
        var requestId = Guid.NewGuid();
        var host = fixture.CreateReplayCoordinatorHost(
            requestId,
            fromUtc,
            "Wait for the existing delivery lease");

        try
        {
            await host.StartAsync();
            await WaitForManifestAsync(requestId, expectedCount: 1);
            await Task.Delay(TimeSpan.FromSeconds(2));
            var waiting = await ReadReplayStateAsync(requestId);
            Assert.Equal("Pending", waiting.Items[seed.EventId].State);
            Assert.Null(waiting.Items[seed.EventId].AssignedRetryCycle);
            Assert.Equal("Leased", waiting.Deliveries[seed.EventId].State);
            Assert.Equal(5, waiting.Deliveries[seed.EventId].RetryCycle);

            await using (var context = fixture.CreateChildrenDbContext())
            {
                var delivery = await context.OutboxDeliveries.SingleAsync(item => item.EventId == seed.EventId);
                delivery.LeaseUntilUtc = DateTimeOffset.UtcNow.AddSeconds(-1);
                await context.SaveChangesAsync();
            }

            await WaitForAssignedItemsAsync(requestId, expectedCount: 1);
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(host);
        }

        var settled = await ReadReplayStateAsync(requestId);
        Assert.Equal("Queued", settled.Items[seed.EventId].State);
        Assert.Equal(6, settled.Items[seed.EventId].AssignedRetryCycle);
        Assert.Equal(6, settled.Deliveries[seed.EventId].RetryCycle);
        Assert.Equal(7, settled.Deliveries[seed.EventId].AttemptCount);
        Assert.Equal(0, settled.Deliveries[seed.EventId].CycleAttemptCount);
    }

    [ChildrenReplayFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalEventHubs")]
    public async Task Configured_target_mismatch_leaves_active_manifest_and_original_delivery_untouched()
    {
        await fixture.ResetChildrenReplayDatabaseAsync();
        var fromUtc = DateTimeOffset.UtcNow.AddHours(-1);
        var seed = await SeedEventAsync(fixture, fromUtc.AddMinutes(1), "NeedsAttention", 4, 9);
        var requestId = Guid.NewGuid();
        var runtimeTarget = CurrentReplayTarget();
        var intent = CreateIntent(requestId, fromUtc, "Target mismatch guard");
        await using (var context = fixture.CreateChildrenDbContext())
        {
            var request = new ChildrenReplayRequestRecord
            {
                RequestId = requestId,
                RequestHash = intent.RequestHash,
                ProducerNamespace = runtimeTarget.Namespace + "-old",
                EventHubName = runtimeTarget.EventHubName,
                FromUtc = fromUtc,
                Reason = intent.Reason,
                CapturedAtUtc = DateTimeOffset.UtcNow,
                State = "Running",
                Items =
                [
                    new ChildrenReplayItemRecord
                    {
                        RequestId = requestId,
                        EventId = seed.EventId,
                        State = "Pending"
                    }
                ]
            };
            context.ReplayRequests.Add(request);
            await context.SaveChangesAsync();
        }

        var host = fixture.CreateReplayCoordinatorHost(
            requestId,
            fromUtc,
            intent.Reason);
        try
        {
            await host.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(host);
        }

        var after = await ReadReplayStateAsync(requestId);
        Assert.Equal("Running", after.RequestState);
        Assert.Equal("Pending", after.Items[seed.EventId].State);
        Assert.Null(after.Items[seed.EventId].AssignedRetryCycle);
        Assert.Equal("NeedsAttention", after.Deliveries[seed.EventId].State);
        Assert.Equal(4, after.Deliveries[seed.EventId].RetryCycle);
        Assert.Equal(9, after.Deliveries[seed.EventId].AttemptCount);
    }

    [ChildrenReplayFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalEventHubs")]
    public async Task Completed_replay_request_is_not_rearmed_when_its_terminal_id_is_restarted()
    {
        await fixture.ResetChildrenReplayDatabaseAsync();
        var fromUtc = DateTimeOffset.UtcNow.AddHours(-1);
        var seed = await SeedEventAsync(fixture, fromUtc.AddMinutes(1), "Sent", 7, 11);
        var requestId = Guid.NewGuid();
        var intent = CreateIntent(requestId, fromUtc, "Terminal replay must not rearm");
        await using (var context = fixture.CreateChildrenDbContext())
        {
            context.ReplayRequests.Add(new ChildrenReplayRequestRecord
            {
                RequestId = requestId,
                RequestHash = intent.RequestHash,
                ProducerNamespace = intent.ProducerNamespace,
                EventHubName = intent.EventHubName,
                FromUtc = intent.FromUtc,
                Reason = intent.Reason,
                CapturedAtUtc = DateTimeOffset.UtcNow,
                State = "Completed",
                Items =
                [
                    new ChildrenReplayItemRecord
                    {
                        RequestId = requestId,
                        EventId = seed.EventId,
                        AssignedRetryCycle = 7,
                        State = "Succeeded"
                    }
                ]
            });
            await context.SaveChangesAsync();
        }

        var host = fixture.CreateReplayCoordinatorHost(requestId, fromUtc, intent.Reason);
        try
        {
            await host.StartAsync();
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        finally
        {
            await fixture.StopAndDisposeReceiverHostAsync(host);
        }

        var state = await ReadReplayStateAsync(requestId);
        Assert.Equal("Completed", state.RequestState);
        Assert.Equal("Succeeded", state.Items[seed.EventId].State);
        Assert.Equal(7, state.Items[seed.EventId].AssignedRetryCycle);
        Assert.Equal("Sent", state.Deliveries[seed.EventId].State);
        Assert.Equal(7, state.Deliveries[seed.EventId].RetryCycle);
        Assert.Equal(11, state.Deliveries[seed.EventId].AttemptCount);
    }

    [IntakeTransportFact]
    [Trait("ExecutionMode", "SqlServer2025AndLocalTransports")]
    public async Task U3_empty_checkpoint_container_ignores_old_high_watermark_and_preserves_sql_and_quarantine_evidence()
    {
        await fixture.ResetSantaClausDatabaseAsync();
        var oldContainerName = $"sc-old-{Guid.NewGuid():N}";
        var newContainerName = $"sc-new-{Guid.NewGuid():N}";
        var oldContainer = new BlobContainerClient(fixture.StorageConnectionString, oldContainerName);
        var newContainer = new BlobContainerClient(fixture.StorageConnectionString, newContainerName);
        var hubName = fixture.EventHubName;
        var partitionId = fixture.PartitionId;
        var namespaceName = RuntimeNamespace(fixture.EventHubsConnectionString);
        var registration = new U3Registration(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());
        var firstEventId = Guid.NewGuid();
        var replayEventId = Guid.NewGuid();
        var finalEventId = Guid.NewGuid();
        var validPayload = CreateU3WireEvent(registration, firstEventId);
        var replayPayload = CreateU3WireEvent(registration, replayEventId);
        var finalPayload = CreateU3WireEvent(registration, finalEventId);
        var poison = Encoding.UTF8.GetBytes("{u3-poison");
        var poisonHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(poison));
        var originalPoisonId = Guid.NewGuid();
        await using var producer = new EventHubProducerClient(fixture.EventHubsConnectionString, hubName);

        try
        {
            await oldContainer.CreateIfNotExistsAsync();
            await newContainer.CreateIfNotExistsAsync();
            await SendU3EventAsync(producer, partitionId, validPayload);
            await SendU3EventAsync(producer, partitionId, replayPayload);
            await SendU3EventAsync(producer, partitionId, poison);

            var parsed = new ChildrenCloudEventReader().Read(validPayload);
            var sourceRegistration = parsed.Registration;
            await fixture.CreateStore().ReceiveAsync(
                new ReceivedRegistration(
                    parsed.EventId,
                    parsed.OccurredAtUtc,
                    DateTimeOffset.UtcNow,
                    sourceRegistration.LetterId,
                    sourceRegistration.RequestId,
                    sourceRegistration.ChildReference,
                    sourceRegistration.SeasonYear,
                    sourceRegistration.ChildName,
                    sourceRegistration.ChildEmail,
                    sourceRegistration.OriginalText,
                    sourceRegistration.Wishes.Select(wish => new ReceivedWish(
                        wish.WishId,
                        wish.Ordinal,
                        wish.OriginalText,
                        wish.OriginalQuantityText)).ToArray(),
                    parsed.RegistrationHash,
                    parsed.PayloadHash,
                    parsed.TraceParent,
                    parsed.TraceState,
                    "EventHubs",
                    namespaceName,
                    hubName,
                    partitionId,
                    1),
                CancellationToken.None);
            await fixture.CreateStore().RecordQuarantineAsync(
                new QuarantineObservation(
                    originalPoisonId,
                    poison,
                    poisonHash,
                    "invalid_cloud_event",
                    DateTimeOffset.UtcNow,
                    namespaceName,
                    hubName,
                    partitionId,
                    1_000_001,
                    """{"partitionId":"0","sequenceNumber":1000001,"recovery":"before-broker-recreation"}"""),
                CancellationToken.None);

            const long oldHighWatermark = 1_000_000;
            const string oldOffset = "1000000000000";
            var oldCheckpointStore = new BlobCheckpointStore(oldContainer);
            await oldCheckpointStore.UpdateCheckpointAsync(
                namespaceName,
                hubName,
                fixture.ConsumerGroupName,
                partitionId,
                "u3-old-store-fixture",
                new CheckpointPosition(oldOffset, oldHighWatermark),
                CancellationToken.None);
            var oldCheckpoint = await oldCheckpointStore.GetCheckpointAsync(
                namespaceName,
                hubName,
                fixture.ConsumerGroupName,
                partitionId,
                CancellationToken.None);
            Assert.NotNull(oldCheckpoint);
            var oldPosition = oldCheckpoint.StartingPosition.ToString();

            var firstHost = fixture.CreateReceiverHost(newContainerName);
            try
            {
                await firstHost.StartAsync();
                await WaitForU3InboxAsync(replayEventId);
                await WaitForU3QuarantineAsync(poisonHash);
                await Task.Delay(TimeSpan.FromSeconds(5.5));
                await SendU3EventAsync(producer, partitionId, finalPayload);
                await WaitForU3InboxAsync(finalEventId);
            }
            finally
            {
                await fixture.StopAndDisposeReceiverHostAsync(firstHost);
            }

            var newCheckpointStore = new BlobCheckpointStore(newContainer);
            var newCheckpoint = await newCheckpointStore.GetCheckpointAsync(
                namespaceName,
                hubName,
                fixture.ConsumerGroupName,
                partitionId,
                CancellationToken.None);
            Assert.NotNull(newCheckpoint);
            Assert.NotEqual(oldPosition, newCheckpoint.StartingPosition.ToString());
            await using (var context = fixture.CreateDbContext())
            {
                var deliveredSequence = await context.Inbox
                    .Where(item => item.EventId == finalEventId)
                    .Select(item => item.SequenceNumber)
                    .SingleAsync();
                Assert.True(deliveredSequence.HasValue);
                Assert.True(deliveredSequence.Value < oldHighWatermark);
            }

            var beforeRestart = await ReadU3CountsAsync(registration.LetterId, poisonHash, originalPoisonId);
            Assert.Equal(3, beforeRestart.InboxCount);
            Assert.Equal(1, beforeRestart.LetterCount);
            Assert.Equal(1, beforeRestart.JobCount);
            Assert.Equal(2, beforeRestart.PoisonCount);
            Assert.True(beforeRestart.OriginalPoisonRetained);

            var restartHost = fixture.CreateReceiverHost(newContainerName);
            try
            {
                await restartHost.StartAsync();
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
            finally
            {
                await fixture.StopAndDisposeReceiverHostAsync(restartHost);
            }

            Assert.Equal(
                beforeRestart,
                await ReadU3CountsAsync(registration.LetterId, poisonHash, originalPoisonId));
            var retainedOldCheckpoint = await oldCheckpointStore.GetCheckpointAsync(
                namespaceName,
                hubName,
                fixture.ConsumerGroupName,
                partitionId,
                CancellationToken.None);
            Assert.Equal(oldPosition, retainedOldCheckpoint?.StartingPosition.ToString());

            var suiteBarrierHost = fixture.CreateReceiverHost(fixture.TransportCheckpointContainerName);
            try
            {
                await suiteBarrierHost.StartAsync();
                var firstBarrierId = Guid.NewGuid();
                await SendU3EventAsync(producer, partitionId, CreateU3WireEvent(registration, firstBarrierId));
                await WaitForU3InboxAsync(firstBarrierId);
                await Task.Delay(TimeSpan.FromSeconds(5.5));
                var secondBarrierId = Guid.NewGuid();
                await SendU3EventAsync(producer, partitionId, CreateU3WireEvent(registration, secondBarrierId));
                await WaitForU3InboxAsync(secondBarrierId);
            }
            finally
            {
                await fixture.StopAndDisposeReceiverHostAsync(suiteBarrierHost);
            }
        }
        finally
        {
            await oldContainer.DeleteIfExistsAsync();
            await newContainer.DeleteIfExistsAsync();
        }
    }

    private static ChildrenReplayIntent CreateIntent(Guid requestId, DateTimeOffset fromUtc, string reason)
    {
        var options = new ChildrenOptions
        {
            UseLocalTransports = true,
            ReplayRequestId = requestId.ToString("D"),
            ReplayFromUtc = fromUtc.ToUniversalTime().ToString("O"),
            ReplayReason = reason,
            EventHubName = Environment.GetEnvironmentVariable("SANTACLAUS_REPLAY_TEST_EVENTHUB_NAME")!
        };
        var runtimeNamespace = ChildrenReplayIntent.RuntimeNamespace(
            options,
            Environment.GetEnvironmentVariable("SANTACLAUS_REPLAY_TEST_EVENTHUBS_CONNECTION_STRING"));
        return ChildrenReplayIntent.FromOptions(
            options,
            runtimeNamespace,
            options.EventHubName.ToLowerInvariant());
    }

    private static (string Namespace, string EventHubName) CurrentReplayTarget()
    {
        var intent = CreateIntent(Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(-1), "target");
        return (intent.ProducerNamespace, intent.EventHubName);
    }

    private static async Task<ReplaySeed> SeedEventAsync(
        SqlServerIntakeFixture fixture,
        DateTimeOffset occurredAtUtc,
        string deliveryState,
        int retryCycle,
        int lifetimeAttempts,
        DateTimeOffset? leaseUntilUtc = null)
    {
        var eventId = Guid.NewGuid();
        var letterId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            specversion = "1.0",
            id = eventId,
            source = "urn:pirloverflow:saas:children",
            type = "children.letter-submitted.v2",
            subject = $"letters/{letterId:D}",
            time = occurredAtUtc,
            datacontenttype = "application/json",
            correlationid = letterId,
            causationid = requestId,
            data = new
            {
                letterId,
                requestId,
                childReference = Guid.NewGuid(),
                seasonYear = 2026,
                childName = "Replay test child",
                childEmail = "replay@example.test",
                originalText = "Original replay source fact",
                wishes = new[]
                {
                    new
                    {
                        wishId = Guid.NewGuid(),
                        ordinal = 1,
                        originalText = "A book",
                        originalQuantityText = "1"
                    }
                }
            }
        });
        var leaseAttemptId = deliveryState == "Leased" ? Guid.NewGuid() : (Guid?)null;
        await using var context = fixture.CreateChildrenDbContext();
        context.Letters.Add(new LetterRecord
        {
            LetterId = letterId,
            ChildName = "Replay test child",
            ChildEmail = "replay@example.test",
            OriginalText = "Original replay source fact",
            SubmittedAtUtc = occurredAtUtc,
            AggregateVersion = 1,
            ChildReference = Guid.NewGuid(),
            SeasonYear = 2026,
            RegistrationVersion = 2
        });
        context.SubmissionRequests.Add(new SubmissionRequestRecord
        {
            RequestId = requestId,
            LetterId = letterId,
            RequestBodyHash = Guid.NewGuid().ToString("N"),
            ContractVersion = 2
        });
        context.IntegrationEvents.Add(new IntegrationEventRecord
        {
            EventId = eventId,
            LetterId = letterId,
            RequestId = requestId,
            EventType = "children.letter-submitted.v2",
            OccurredAtUtc = occurredAtUtc,
            PayloadJson = System.Text.Encoding.UTF8.GetString(payload)
        });
        context.OutboxDeliveries.Add(new OutboxDeliveryRecord
        {
            EventId = eventId,
            State = deliveryState,
            AttemptCount = lifetimeAttempts,
            AttemptNumber = lifetimeAttempts,
            RetryCycle = retryCycle,
            CycleAttemptCount = deliveryState == "Leased" ? 1 : lifetimeAttempts,
            CycleStartedAtUtc = now.AddMinutes(-10),
            CycleDeadlineUtc = now.AddMinutes(2),
            RetryPolicySnapshot = """{"maxAttempts":8}""",
            FailureClass = deliveryState == "NeedsAttention" ? "Transient" : null,
            FailureConfigurationRevision = deliveryState == "NeedsAttention" ? "old-policy" : null,
            NextAttemptAtUtc = deliveryState == "Leased" ? now : null,
            LeaseId = leaseAttemptId,
            LeaseUntilUtc = leaseUntilUtc,
            ActiveAttemptId = leaseAttemptId,
            ActiveAttemptStartedAtUtc = deliveryState == "Leased" ? now.AddSeconds(-5) : null,
            PublishedAtUtc = deliveryState == "Sent" ? now : null,
            LastErrorCode = deliveryState == "NeedsAttention" ? "outbox_retry_budget_exhausted" : null
        });
        await context.SaveChangesAsync();
        return new ReplaySeed(eventId, letterId, requestId);
    }

    private async Task WaitForManifestAsync(Guid requestId, int expectedCount) =>
        await WaitUntilAsync(async () =>
        {
            await using var context = fixture.CreateChildrenDbContext();
            return await context.ReplayItems.CountAsync(item => item.RequestId == requestId) == expectedCount;
        });

    private async Task WaitForAssignedItemsAsync(Guid requestId, int expectedCount) =>
        await WaitUntilAsync(async () =>
        {
            await using var context = fixture.CreateChildrenDbContext();
            return await context.ReplayItems.CountAsync(item =>
                item.RequestId == requestId
                && item.State == "Queued"
                && item.AssignedRetryCycle != null) == expectedCount;
        });

    private async Task<ReplayState> ReadReplayStateAsync(Guid requestId)
    {
        await using var context = fixture.CreateChildrenDbContext();
        var request = await context.ReplayRequests.AsNoTracking()
            .SingleAsync(item => item.RequestId == requestId);
        var items = await context.ReplayItems.AsNoTracking()
            .Where(item => item.RequestId == requestId)
            .ToDictionaryAsync(item => item.EventId, item => new ReplayItemState(item.State, item.AssignedRetryCycle));
        var deliveries = await context.OutboxDeliveries.AsNoTracking()
            .Where(item => items.Keys.ToArray().Contains(item.EventId))
            .ToDictionaryAsync(
                item => item.EventId,
                item => new ReplayDeliveryState(
                    item.State,
                    item.RetryCycle,
                    item.AttemptCount,
                    item.CycleAttemptCount));
        var requestCount = await context.ReplayRequests.CountAsync();
        return new ReplayState(
            requestCount,
            request.State,
            request.RequestHash,
            request.Reason,
            items,
            deliveries);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (!await condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), timeout.Token);
        }
    }

    private static byte[] CreateU3WireEvent(U3Registration registration, Guid eventId) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            specversion = "1.0",
            id = eventId,
            source = "urn:pirloverflow:saas:children",
            type = "children.letter-submitted.v2",
            subject = $"letters/{registration.LetterId:D}",
            time = DateTimeOffset.UtcNow,
            datacontenttype = "application/json",
            correlationid = registration.LetterId,
            causationid = registration.RequestId,
            data = new
            {
                letterId = registration.LetterId,
                requestId = registration.RequestId,
                childReference = registration.ChildReference,
                seasonYear = 2026,
                childName = "U3 test child",
                childEmail = "u3@example.test",
                originalText = "U3 durable original",
                wishes = new[]
                {
                    new
                    {
                        wishId = registration.WishId,
                        ordinal = 1,
                        originalText = "A book",
                        originalQuantityText = "1"
                    }
                }
            }
        });

    private static string RuntimeNamespace(string connectionString)
    {
        var endpointSetting = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .First(part => part.StartsWith("Endpoint=", StringComparison.OrdinalIgnoreCase));
        return new Uri(endpointSetting["Endpoint=".Length..], UriKind.Absolute).Authority.ToLowerInvariant();
    }

    private static async Task SendU3EventAsync(
        EventHubProducerClient producer,
        string partitionId,
        byte[] payload)
    {
        using var batch = await producer.CreateBatchAsync(new CreateBatchOptions { PartitionId = partitionId });
        Assert.True(batch.TryAdd(new EventData(BinaryData.FromBytes(payload))));
        await producer.SendAsync(batch);
    }

    private async Task<TransportCounts> ReadU3CountsAsync(
        Guid letterId,
        string poisonHash,
        Guid originalPoisonId)
    {
        await using var context = fixture.CreateDbContext();
        var oldObservation = await context.Quarantine.AsNoTracking()
            .SingleOrDefaultAsync(item => item.QuarantineId == originalPoisonId);
        return new TransportCounts(
            await context.Inbox.CountAsync(item => item.LetterId == letterId),
            await context.Letters.CountAsync(item => item.LetterId == letterId),
            await context.EvaluationJobs.CountAsync(item => item.LetterId == letterId),
            await context.Quarantine.CountAsync(item => item.PayloadHash == poisonHash),
            oldObservation is not null
                && oldObservation.OriginalBytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes("{u3-poison")));
    }

    private async Task WaitForU3InboxAsync(Guid eventId) =>
        await WaitUntilAsync(async () =>
        {
            await using var context = fixture.CreateDbContext();
            return await context.Inbox.AnyAsync(item => item.EventId == eventId);
        });

    private async Task WaitForU3QuarantineAsync(string payloadHash) =>
        await WaitUntilAsync(async () =>
        {
            await using var context = fixture.CreateDbContext();
            return await context.Quarantine.AnyAsync(item => item.PayloadHash == payloadHash);
        });

    private sealed record ReplaySeed(Guid EventId, Guid LetterId, Guid RequestId);

    private sealed record ReplayItemState(string State, int? AssignedRetryCycle);

    private sealed record ReplayDeliveryState(string State, int RetryCycle, long AttemptCount, int CycleAttemptCount);

    private sealed record ReplayState(
        int RequestCount,
        string RequestState,
        string RequestHash,
        string Reason,
        IReadOnlyDictionary<Guid, ReplayItemState> Items,
        IReadOnlyDictionary<Guid, ReplayDeliveryState> Deliveries);

    private sealed record U3Registration(Guid LetterId, Guid RequestId, Guid ChildReference, Guid WishId);

    private sealed record TransportCounts(
        int InboxCount,
        int LetterCount,
        int JobCount,
        int PoisonCount,
        bool OriginalPoisonRetained);
}

public sealed class SqlServerIntakeFixture : IAsyncLifetime
{
    public const string ConnectionStringVariable = "SANTACLAUS_INTAKE_TEST_SQL_CONNECTION_STRING";
    private readonly string? _adminConnectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
    public string TransportCheckpointContainerName { get; } = $"sc-intake-{Guid.NewGuid():N}";
    private string? _databaseName;
    private string? _testConnectionString;
    private string? _childrenDatabaseName;
    private string? _childrenConnectionString;

    public string StorageConnectionString =>
        GetRequiredEnvironmentVariable("SANTACLAUS_INTAKE_TEST_STORAGE_CONNECTION_STRING");

    public string EventHubsConnectionString =>
        GetRequiredEnvironmentVariable("SANTACLAUS_INTAKE_TEST_EVENTHUBS_CONNECTION_STRING");

    public string EventHubName =>
        GetRequiredEnvironmentVariable("SANTACLAUS_INTAKE_TEST_EVENTHUB_NAME");

    public string ConsumerGroupName =>
        GetRequiredEnvironmentVariable("SANTACLAUS_INTAKE_TEST_CONSUMER_GROUP");

    public string PartitionId =>
        GetRequiredEnvironmentVariable("SANTACLAUS_INTAKE_TEST_PARTITION_ID");

    public string ReplayEventHubsConnectionString =>
        GetRequiredEnvironmentVariable("SANTACLAUS_REPLAY_TEST_EVENTHUBS_CONNECTION_STRING");

    public string ReplayEventHubName =>
        GetRequiredEnvironmentVariable("SANTACLAUS_REPLAY_TEST_EVENTHUB_NAME");

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_adminConnectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionStringVariable} to a SQL Server 2025 connection with permission to create and drop a uniquely named disposable test database.");
        }

        var adminBuilder = new SqlConnectionStringBuilder(_adminConnectionString)
        {
            InitialCatalog = "master"
        };
        await using var connection = new SqlConnection(adminBuilder.ConnectionString);
        await connection.OpenAsync();
        await using (var versionCommand = connection.CreateCommand())
        {
            versionCommand.CommandText = "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ProductVersion'))";
            var version = (string?)await versionCommand.ExecuteScalarAsync();
            if (version is null || !version.StartsWith("17.", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"The intake recovery suite requires SQL Server 2025 (major version 17); connected version was '{version}'.");
            }
        }

        _databaseName = $"SantaClausIntake_{Guid.NewGuid():N}";
        await using (var createCommand = connection.CreateCommand())
        {
            createCommand.CommandText = $"CREATE DATABASE [{_databaseName}]";
            await createCommand.ExecuteNonQueryAsync();
        }
        _childrenDatabaseName = $"ChildrenReplayIntake_{Guid.NewGuid():N}";
        await using (var createCommand = connection.CreateCommand())
        {
            createCommand.CommandText = $"CREATE DATABASE [{_childrenDatabaseName}]";
            await createCommand.ExecuteNonQueryAsync();
        }

        var testBuilder = new SqlConnectionStringBuilder(_adminConnectionString)
        {
            InitialCatalog = _databaseName
        };
        _testConnectionString = testBuilder.ConnectionString;
        var childrenBuilder = new SqlConnectionStringBuilder(_adminConnectionString)
        {
            InitialCatalog = _childrenDatabaseName
        };
        _childrenConnectionString = childrenBuilder.ConnectionString;
        try
        {
            await using var context = CreateDbContext();
            await context.Database.EnsureCreatedAsync();
            await using var childrenContext = CreateChildrenDbContext();
            await childrenContext.Database.EnsureCreatedAsync();
        }
        catch
        {
            await DropDatabaseAsync(connection, _childrenDatabaseName);
            await DropDatabaseAsync(connection, _databaseName);
            throw;
        }
    }

    public SantaClausDbContext CreateDbContext()
    {
        if (_testConnectionString is null)
        {
            throw new InvalidOperationException("The SQL Server intake fixture has not been initialized.");
        }

        var options = new DbContextOptionsBuilder<SantaClausDbContext>()
            .UseSqlServer(_testConnectionString)
            .Options;
        return new SantaClausDbContext(options);
    }

    public ChildrenDbContext CreateChildrenDbContext()
    {
        if (_childrenConnectionString is null)
        {
            throw new InvalidOperationException("The Children replay SQL fixture has not been initialized.");
        }

        var options = new DbContextOptionsBuilder<ChildrenDbContext>()
            .UseSqlServer(_childrenConnectionString)
            .Options;
        return new ChildrenDbContext(options);
    }

    public async Task ResetSantaClausDatabaseAsync()
    {
        await using var master = await OpenMasterConnectionAsync();
        await DropDatabaseAsync(master, _databaseName);
        _databaseName = $"SantaClausIntake_{Guid.NewGuid():N}";
        await CreateDatabaseAsync(master, _databaseName);
        _testConnectionString = BuildDatabaseConnectionString(_adminConnectionString!, _databaseName);
        await using var context = CreateDbContext();
        await context.Database.EnsureCreatedAsync();
    }

    public async Task ResetChildrenReplayDatabaseAsync()
    {
        await using var master = await OpenMasterConnectionAsync();
        await DropDatabaseAsync(master, _childrenDatabaseName);
        _childrenDatabaseName = $"ChildrenReplayIntake_{Guid.NewGuid():N}";
        await CreateDatabaseAsync(master, _childrenDatabaseName);
        _childrenConnectionString = BuildDatabaseConnectionString(_adminConnectionString!, _childrenDatabaseName);
        await using var context = CreateChildrenDbContext();
        await context.Database.EnsureCreatedAsync();
    }

    public LetterCaseStore CreateStore() =>
        new(new TestDbContextFactory(this), TimeProvider.System);

    public IHost CreateReceiverHost(
        string checkpointContainerName,
        IIntakeStore? intakeStoreOverride = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:children-letters"] = EventHubsConnectionString,
            ["ConnectionStrings:checkpoints"] = StorageConnectionString
        };
        return Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
            .ConfigureServices((_, services) =>
            {
                services.Configure<SantaClausOptions>(options =>
                {
                    options.UseLocalTransports = true;
                    options.Intake.EventHubName = EventHubName;
                    options.Intake.ConsumerGroupName = ConsumerGroupName;
                    options.Intake.CheckpointContainerName = checkpointContainerName;
                });
                services.AddDbContextFactory<SantaClausDbContext>(
                    options => options.UseSqlServer(_testConnectionString));
                services.AddSingleton(TimeProvider.System);
                services.AddSingleton<ChildrenCloudEventReader>();
                services.AddScoped<LetterCaseStore>();
                services.AddScoped<IIntakeStore>(provider =>
                    intakeStoreOverride ?? provider.GetRequiredService<LetterCaseStore>());
                services.AddScoped<ReceiveLetterHandler>();
                services.AddSingleton<ChildrenLetterReceiver>();
                services.AddHostedService<ChildrenLetterReceiver>(
                    provider => provider.GetRequiredService<ChildrenLetterReceiver>());
            })
            .Build();
    }

    public IHost CreateReplayCoordinatorHost(
        Guid? requestId,
        DateTimeOffset? fromUtc,
        string? reason,
        string? eventHubsConnectionString = null,
        string? eventHubName = null)
    {
        var producerConnectionString = eventHubsConnectionString ?? ReplayEventHubsConnectionString;
        var configuredEventHubName = eventHubName ?? ReplayEventHubName;
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:children-letters"] = producerConnectionString
        };
        return Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
            .ConfigureServices((_, services) =>
            {
                services.Configure<ChildrenOptions>(options =>
                {
                    options.UseLocalTransports = true;
                    options.EventHubName = configuredEventHubName;
                    options.ReplayRequestId = requestId?.ToString("D");
                    options.ReplayFromUtc = fromUtc?.ToUniversalTime().ToString("O");
                    options.ReplayReason = reason;
                });
                services.AddDbContextFactory<ChildrenDbContext>(
                    options => options.UseSqlServer(_childrenConnectionString));
                services.AddSingleton(TimeProvider.System);
                services.AddSingleton<IEventHubsCapacityProbe, EventHubsCapacityProbe>();
                services.AddSingleton<ChildrenReplayCoordinator>();
                services.AddHostedService<ChildrenReplayCoordinator>(
                    provider => provider.GetRequiredService<ChildrenReplayCoordinator>());
            })
            .Build();
    }

    public async Task StopAndDisposeReceiverHostAsync(IHost host)
    {
        await host.StopAsync();
        await ((IAsyncDisposable)host).DisposeAsync();
    }

    public async Task DisposeAsync()
    {
        if (_databaseName is null || string.IsNullOrWhiteSpace(_adminConnectionString))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SANTACLAUS_INTAKE_TEST_STORAGE_CONNECTION_STRING")))
        {
            await new BlobContainerClient(StorageConnectionString, TransportCheckpointContainerName)
                .DeleteIfExistsAsync();
        }

        var adminBuilder = new SqlConnectionStringBuilder(_adminConnectionString)
        {
            InitialCatalog = "master"
        };
        await using var connection = new SqlConnection(adminBuilder.ConnectionString);
        await connection.OpenAsync();
        await DropDatabaseAsync(connection, _childrenDatabaseName);
        await DropDatabaseAsync(connection, _databaseName);
        _databaseName = null;
        _testConnectionString = null;
        _childrenDatabaseName = null;
        _childrenConnectionString = null;
    }

    private static async Task DropDatabaseAsync(SqlConnection connection, string? databaseName)
    {
        if (databaseName is null)
        {
            return;
        }

        await using var dropCommand = connection.CreateCommand();
        dropCommand.CommandText =
            $"IF DB_ID(N'{databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END";
        await dropCommand.ExecuteNonQueryAsync();
    }

    private async Task<SqlConnection> OpenMasterConnectionAsync()
    {
        var builder = new SqlConnectionStringBuilder(_adminConnectionString)
        {
            InitialCatalog = "master"
        };
        var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task CreateDatabaseAsync(SqlConnection connection, string databaseName)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE [{databaseName}]";
        await command.ExecuteNonQueryAsync();
    }

    private static string BuildDatabaseConnectionString(string adminConnectionString, string databaseName)
    {
        var builder = new SqlConnectionStringBuilder(adminConnectionString)
        {
            InitialCatalog = databaseName
        };
        return builder.ConnectionString;
    }

    private static string GetRequiredEnvironmentVariable(string name) =>
        Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException($"Set {name} to opt in to transport recovery integration tests.");

    private sealed class TestDbContextFactory(SqlServerIntakeFixture fixture) : IDbContextFactory<SantaClausDbContext>
    {
        public SantaClausDbContext CreateDbContext() => fixture.CreateDbContext();

        public Task<SantaClausDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }
    }
}

public sealed class IntakeSqlFactAttribute : FactAttribute
{
    public IntakeSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(SqlServerIntakeFixture.ConnectionStringVariable)))
        {
            Skip =
                $"Set {SqlServerIntakeFixture.ConnectionStringVariable} to opt in to disposable SQL Server 2025 intake recovery tests.";
        }
    }
}

public sealed class IntakeTransportFactAttribute : FactAttribute
{
    private static readonly string[] RequiredTransportVariables =
    {
        SqlServerIntakeFixture.ConnectionStringVariable,
        "SANTACLAUS_INTAKE_TEST_EVENTHUBS_CONNECTION_STRING",
        "SANTACLAUS_INTAKE_TEST_STORAGE_CONNECTION_STRING",
        "SANTACLAUS_INTAKE_TEST_EVENTHUB_NAME",
        "SANTACLAUS_INTAKE_TEST_CONSUMER_GROUP",
        "SANTACLAUS_INTAKE_TEST_PARTITION_ID"
    };

    public IntakeTransportFactAttribute()
    {
        var missing = RequiredTransportVariables
            .Where(name => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)))
            .ToArray();
        if (missing.Length > 0)
        {
            Skip =
                $"Set SQL Server 2025 and isolated Event Hubs/Azurite connection strings to run this transport recovery case; missing: {string.Join(", ", missing)}.";
        }
    }
}

public sealed class ChildrenReplayFactAttribute : FactAttribute
{
    private static readonly string[] RequiredReplayVariables =
    {
        SqlServerIntakeFixture.ConnectionStringVariable,
        "SANTACLAUS_REPLAY_TEST_EVENTHUBS_CONNECTION_STRING",
        "SANTACLAUS_REPLAY_TEST_EVENTHUB_NAME"
    };

    public ChildrenReplayFactAttribute()
    {
        var missing = RequiredReplayVariables
            .Where(name => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)))
            .ToArray();
        if (missing.Length > 0)
        {
            Skip =
                $"Set SQL Server 2025 and isolated local Event Hubs settings to run Children replay SQL integration cases; missing: {string.Join(", ", missing)}.";
        }
    }
}
