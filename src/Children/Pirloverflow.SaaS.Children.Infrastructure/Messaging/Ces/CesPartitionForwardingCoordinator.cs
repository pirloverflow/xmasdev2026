namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

public sealed class CesPartitionForwardingCoordinator(
    CesChangeEventReassembler reassembler,
    CesApplicationEventReader reader,
    PartitionForwardingProgress progress,
    IApplicationEventForwarder forwarder)
{
    public PartitionForwardingProgress Progress { get; } = progress;

    public async Task<CesApplicationEvent?> ProcessAsync(
        CesEventSegment segment,
        Func<CancellationToken, Task> checkpoint,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(checkpoint);

        Progress.Receive(segment.SequenceNumber);
        var reassembled = reassembler.Add(segment);
        if (reassembled is null)
        {
            return null;
        }

        var applicationEvent = reader.Read(reassembled);
        await forwarder.ForwardAsync(applicationEvent, cancellationToken);

        foreach (var resolvedSequenceNumber in reassembled.SequenceNumbers)
        {
            Progress.ResolveContiguousThrough(resolvedSequenceNumber);
        }

        if (Progress.LastSafeSequenceNumber == segment.SequenceNumber)
        {
            await checkpoint(cancellationToken);
        }

        return applicationEvent;
    }
}
