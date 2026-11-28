namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface IEventHubsCapacityProbe
{
    Task<CapacityProbeResult> CheckAsync(
        ReadOnlyMemory<byte> payloadUtf8,
        CancellationToken cancellationToken);

    Task<CapacityProbeResult> CheckAsync(
        ReadOnlyMemory<byte> payloadUtf8,
        string partitionKey,
        CancellationToken cancellationToken) =>
        CheckAsync(payloadUtf8, cancellationToken);
}

public enum CapacityProbeResult
{
    Fits,
    TooLarge,
    Unavailable
}
