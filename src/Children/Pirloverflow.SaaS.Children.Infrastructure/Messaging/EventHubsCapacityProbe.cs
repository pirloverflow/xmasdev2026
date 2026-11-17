using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class EventHubsCapacityProbe : IEventHubsCapacityProbe, IAsyncDisposable
{
    private readonly EventHubProducerClient _producer;

    public EventHubsCapacityProbe(
        IConfiguration configuration,
        IOptions<ChildrenOptions> options)
    {
        var connectionString = configuration.GetConnectionString("children-letters");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The Event Hubs producer connection is required.");
        }

        _producer = new EventHubProducerClient(
            connectionString,
            options.Value.EventHubName,
            new EventHubProducerClientOptions
            {
                RetryOptions = new EventHubsRetryOptions
                {
                    Mode = EventHubsRetryMode.Fixed,
                    MaximumRetries = 0
                }
            });
    }

    public async Task<CapacityProbeResult> CheckAsync(
        ReadOnlyMemory<byte> payloadUtf8,
        CancellationToken cancellationToken)
        => await CheckAsync(payloadUtf8, null, cancellationToken);

    public async Task<CapacityProbeResult> CheckAsync(
        ReadOnlyMemory<byte> payloadUtf8,
        string? partitionKey,
        CancellationToken cancellationToken)
    {
        try
        {
            using var batch = await _producer.CreateBatchAsync(
                new CreateBatchOptions { PartitionKey = partitionKey },
                cancellationToken);
            return batch.TryAdd(new EventData(payloadUtf8))
                ? CapacityProbeResult.Fits
                : CapacityProbeResult.TooLarge;
        }
        catch (EventHubsException)
        {
            return CapacityProbeResult.Unavailable;
        }
        catch (RequestFailedException)
        {
            return CapacityProbeResult.Unavailable;
        }
    }

    public ValueTask DisposeAsync() => _producer.DisposeAsync();
}
