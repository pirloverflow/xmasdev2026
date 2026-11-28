using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using Azure.Messaging.EventHubs.Consumer;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

namespace Pirloverflow.SaaS.Children.IntegrationTests.Messaging;

public sealed class LetterSubmittedProbe : IAsyncDisposable
{
    public const string EventHubName = "children-letter-submitted-v1";
    public const string ConsumerGroup = "children-probe";
    public const string ActivitySourceName = "Pirloverflow.SaaS.Children.TestProbe";

    private static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    private readonly EventHubConsumerClient _consumer;
    private readonly ConcurrentDictionary<string, CesChangeEventReassembler> _reassemblers = new(StringComparer.Ordinal);
    private readonly CesApplicationEventReader _reader = new("saas");
    private readonly Channel<LetterSubmittedEvent> _events = Channel.CreateUnbounded<LetterSubmittedEvent>();
    private readonly ConcurrentDictionary<Guid, LetterSubmittedEvent> _uniqueEvents = new();
    private readonly CancellationTokenSource _stop = new();
    private Task[] _readers = [];
    private int _readingStarted;
    private int _deliveryCount;
    private TaskCompletionSource<bool> _deliveryChanged = NewSignal();

    private LetterSubmittedProbe(
        EventHubConsumerClient consumer,
        IReadOnlyDictionary<string, long> initialSequenceNumbers,
        IReadOnlyDictionary<string, string?> initialOffsets)
    {
        _consumer = consumer;
        InitialSequenceNumbers = initialSequenceNumbers;
        InitialOffsets = initialOffsets;
    }

    public IReadOnlyDictionary<string, long> InitialSequenceNumbers { get; }

    public IReadOnlyDictionary<string, string?> InitialOffsets { get; }

    public int DeliveryCount => Volatile.Read(ref _deliveryCount);

    public int UniqueEventCount => _uniqueEvents.Count;

    public static async Task<LetterSubmittedProbe> StartAsync(
        string connectionString,
        CancellationToken cancellationToken = default) =>
        await StartCoreAsync(connectionString, startReading: true, cancellationToken);

    public static async Task<LetterSubmittedProbe> StartPausedAsync(
        string connectionString,
        CancellationToken cancellationToken = default) =>
        await StartCoreAsync(connectionString, startReading: false, cancellationToken);

    public void StartReading()
    {
        if (Interlocked.CompareExchange(ref _readingStarted, 1, 0) != 0)
        {
            throw new InvalidOperationException("The CES probe is already reading.");
        }

        _readers = InitialSequenceNumbers
            .Select(pair => ReadPartitionAsync(
                pair.Key,
                pair.Value < 0
                    ? EventPosition.Earliest
                    : EventPosition.FromSequenceNumber(pair.Value, isInclusive: false)))
            .ToArray();
    }

    private static async Task<LetterSubmittedProbe> StartCoreAsync(
        string connectionString,
        bool startReading,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The test Event Hubs receiver connection string is required.");
        }

        var consumer = new EventHubConsumerClient(ConsumerGroup, connectionString, EventHubName);
        var ownershipTransferred = false;
        try
        {
            var partitionIds = await consumer.GetPartitionIdsAsync(cancellationToken);
            if (partitionIds.Length == 0)
            {
                throw new InvalidOperationException("The test Event Hub does not expose any partitions.");
            }

            var initialSequenceNumbers = new Dictionary<string, long>(StringComparer.Ordinal);
            var initialOffsets = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var partitionId in partitionIds)
            {
                var properties = await consumer.GetPartitionPropertiesAsync(partitionId, cancellationToken);
                initialSequenceNumbers.Add(
                    partitionId,
                    properties.IsEmpty ? -1 : properties.LastEnqueuedSequenceNumber);
                initialOffsets.Add(partitionId, properties.IsEmpty ? null : properties.LastEnqueuedOffsetString);
            }

            var probe = new LetterSubmittedProbe(
                consumer,
                new ReadOnlyDictionary<string, long>(initialSequenceNumbers),
                new ReadOnlyDictionary<string, string?>(initialOffsets));
            if (startReading)
            {
                probe.StartReading();
            }

            ownershipTransferred = true;
            return probe;
        }
        finally
        {
            if (!ownershipTransferred)
            {
                await consumer.DisposeAsync();
            }
        }
    }

    public async Task<LetterSubmittedEvent> ReadNextAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            return await _events.Reader.ReadAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ThrowIfIncomplete();
            throw new TimeoutException("No complete Children letter event arrived before the probe timeout.");
        }
    }

    public async Task WaitForDeliveryCountAsync(
        int expectedCount,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            while (DeliveryCount < expectedCount)
            {
                var signal = Volatile.Read(ref _deliveryChanged);
                if (DeliveryCount >= expectedCount)
                {
                    return;
                }

                var completedTask = await Task.WhenAny(signal.Task, _events.Reader.Completion)
                    .WaitAsync(timeoutSource.Token);
                if (completedTask == _events.Reader.Completion)
                {
                    await _events.Reader.Completion;
                    throw new InvalidOperationException("The CES probe stopped before observing all requested deliveries.");
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ThrowIfIncomplete();
            throw new TimeoutException("The expected number of complete CES deliveries was not observed.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await Task.WhenAll(_readers);
        try
        {
            ThrowIfIncomplete();
        }
        finally
        {
            await _consumer.DisposeAsync();
            _events.Writer.TryComplete();
            _stop.Dispose();
        }
    }

    private async Task ReadPartitionAsync(string partitionId, EventPosition startingPosition)
    {
        try
        {
            var reassembler = _reassemblers.GetOrAdd(partitionId, _ => new CesChangeEventReassembler());
            var options = new ReadEventOptions { MaximumWaitTime = TimeSpan.FromSeconds(1) };
            await foreach (var partitionEvent in _consumer.ReadEventsFromPartitionAsync(
                               partitionId,
                               startingPosition,
                               options,
                               _stop.Token))
            {
                var segment = CesChangeEventReassembler.Parse(
                    partitionEvent.Data.EventBody.ToMemory(),
                    partitionEvent.Data.SequenceNumber);
                CesReassembledMessage? reassembled;
                lock (reassembler)
                {
                    reassembled = reassembler.Add(segment);
                }

                if (reassembled is null)
                {
                    continue;
                }

                var applicationEvent = _reader.Read(reassembled);
                var completedEvent = new LetterSubmittedEvent(
                    applicationEvent.EventId,
                    applicationEvent.LetterId,
                    applicationEvent.RequestId,
                    applicationEvent.OccurredAtUtc,
                    Encoding.UTF8.GetString(applicationEvent.PayloadUtf8));
                using var activity = ActivitySource.StartActivity("children.ces.probe.receive");
                activity?.SetTag("children.request_id", completedEvent.RequestId.ToString("D"));
                activity?.SetTag("children.letter_id", completedEvent.LetterId.ToString("D"));
                activity?.SetTag("children.event_id", completedEvent.EventId.ToString("D"));
                Interlocked.Increment(ref _deliveryCount);
                var changed = Interlocked.Exchange(ref _deliveryChanged, NewSignal());
                changed.TrySetResult(true);

                if (_uniqueEvents.TryAdd(completedEvent.EventId, completedEvent))
                {
                    await _events.Writer.WriteAsync(completedEvent, _stop.Token);
                }
                else if (_uniqueEvents[completedEvent.EventId].PayloadJson != completedEvent.PayloadJson)
                {
                    throw new InvalidDataException("A repeated CES event ID carried different application data.");
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _events.Writer.TryComplete(exception);
            await _stop.CancelAsync();
        }
    }

    private void ThrowIfIncomplete()
    {
        foreach (var reassembler in _reassemblers.Values)
        {
            lock (reassembler)
            {
                reassembler.ThrowIfIncomplete();
            }
        }
    }

    private static TaskCompletionSource<bool> NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}

public sealed record LetterSubmittedEvent(
    Guid EventId,
    Guid LetterId,
    Guid RequestId,
    DateTimeOffset OccurredAtUtc,
    string PayloadJson);
