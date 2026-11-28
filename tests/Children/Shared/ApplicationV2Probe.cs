using System.Text;
using System.Threading.Channels;
using Azure.Messaging.EventHubs.Consumer;

namespace Pirloverflow.SaaS.Children.Testing;

public sealed class ApplicationV2Probe : IAsyncDisposable
{
    public const string EventHubName = "children-letters";
    public const string ConsumerGroup = "children-streaming-target-probe";

    private readonly EventHubConsumerClient _consumer;
    private readonly Channel<string> _events = Channel.CreateUnbounded<string>();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task[] _readers;

    private ApplicationV2Probe(
        EventHubConsumerClient consumer,
        IReadOnlyDictionary<string, EventPosition> startingPositions)
    {
        _consumer = consumer;
        _startingPositions = startingPositions;
        _readers = startingPositions.Keys.Select(ReadPartitionAsync).ToArray();
    }

    public static async Task<ApplicationV2Probe> StartAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The target Event Hubs probe connection string is required.");
        }

        var consumer = new EventHubConsumerClient(ConsumerGroup, connectionString, EventHubName);
        var ownershipTransferred = false;
        try
        {
            var partitionIds = await consumer.GetPartitionIdsAsync(cancellationToken);
            if (partitionIds.Length == 0)
            {
                throw new InvalidOperationException("The target Event Hub does not expose any partitions.");
            }

            var startTasks = partitionIds.Select(async partitionId =>
            {
                var properties = await consumer.GetPartitionPropertiesAsync(partitionId, cancellationToken);
                var position = properties.IsEmpty
                    ? EventPosition.Earliest
                    : EventPosition.FromSequenceNumber(properties.LastEnqueuedSequenceNumber, isInclusive: false);
                return (partitionId, position);
            });
            var starts = await Task.WhenAll(startTasks);
            var probe = new ApplicationV2Probe(
                consumer,
                starts.ToDictionary(
                start => start.partitionId,
                start => start.position,
                StringComparer.Ordinal));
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

    private readonly IReadOnlyDictionary<string, EventPosition> _startingPositions;

    public async Task<string> ReadNextAsync(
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
            throw new TimeoutException("No application V2 event arrived before the target probe timeout.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await Task.WhenAll(_readers);
        await _consumer.DisposeAsync();
        _events.Writer.TryComplete();
        _stop.Dispose();
    }

    private async Task ReadPartitionAsync(string partitionId)
    {
        try
        {
            var options = new ReadEventOptions { MaximumWaitTime = TimeSpan.FromSeconds(1) };
            await foreach (var partitionEvent in _consumer.ReadEventsFromPartitionAsync(
                               partitionId,
                               _startingPositions[partitionId],
                               options,
                               _stop.Token))
            {
                await _events.Writer.WriteAsync(
                    Encoding.UTF8.GetString(partitionEvent.Data.EventBody.ToMemory().Span),
                    _stop.Token);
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
}
