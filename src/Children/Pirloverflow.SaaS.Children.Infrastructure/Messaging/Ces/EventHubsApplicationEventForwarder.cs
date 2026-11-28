using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

public interface IApplicationEventForwarder
{
    Task ForwardAsync(CesApplicationEvent applicationEvent, CancellationToken cancellationToken);
}

public sealed class EventHubsApplicationEventForwarder(
    EventHubProducerClient producer,
    IOptions<ChildrenStreamingAdapterOptions> options,
    ILogger<EventHubsApplicationEventForwarder> logger) : IApplicationEventForwarder
{
    private const int MaximumAttempts = 4;

    public async Task ForwardAsync(CesApplicationEvent applicationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(applicationEvent);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var batch = await producer.CreateBatchAsync(
                    new CreateBatchOptions { PartitionKey = applicationEvent.LetterId.ToString("D") },
                    cancellationToken);
                using (batch)
                {
                    if (!batch.TryAdd(new EventData(applicationEvent.PayloadUtf8)))
                    {
                        throw new InvalidDataException("The application event exceeds the target Event Hubs batch capacity.");
                    }

                    await producer.SendAsync(batch, cancellationToken);
                }

                return;
            }
            catch (EventHubsException exception) when (exception.IsTransient && attempt < MaximumAttempts)
            {
                var retrySeconds = Math.Min(
                    options.Value.MaximumRetrySeconds,
                    options.Value.InitialRetrySeconds * (1 << (attempt - 1)));
                logger.LogWarning(
                    "Children application-event forwarding transient failure; attempt {Attempt}; retrying in {RetrySeconds}s.",
                    attempt,
                    retrySeconds);
                await Task.Delay(TimeSpan.FromSeconds(retrySeconds), cancellationToken);
            }
        }
    }
}
