namespace Pirloverflow.SaaS.SantaClaus.Application.Intake;

public sealed class ReceiveLetterHandler(IIntakeStore store)
{
    public Task<IntakeReceiptResult> HandleAsync(
        ReceivedRegistration registration,
        CancellationToken cancellationToken) =>
        store.ReceiveAsync(registration, cancellationToken);
}

public interface IIntakeStore
{
    Task<IntakeReceiptResult> ReceiveAsync(
        ReceivedRegistration registration,
        CancellationToken cancellationToken);

    Task RecordQuarantineAsync(
        QuarantineObservation observation,
        CancellationToken cancellationToken);
}

public sealed record ReceivedRegistration(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset ReceivedAtUtc,
    Guid LetterId,
    Guid RequestId,
    Guid ChildReference,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    IReadOnlyList<ReceivedWish> Wishes,
    string RegistrationHash,
    string PayloadHash,
    string? TraceParent,
    string? TraceState,
    string Transport,
    string? Namespace,
    string? Entity,
    string? PartitionId,
    long? SequenceNumber,
    int RegistrationVersion = 2,
    string EventType = "children.letter-submitted.v2");

public sealed record ReceivedWish(
    Guid WishId,
    int Ordinal,
    string OriginalText,
    string? OriginalQuantityText);

public sealed record QuarantineObservation(
    Guid QuarantineId,
    ReadOnlyMemory<byte> OriginalBytes,
    string PayloadHash,
    string SafeErrorCode,
    DateTimeOffset FirstSeenAtUtc,
    string? Namespace,
    string? Entity,
    string? PartitionId,
    long? SequenceNumber,
    string? MetadataJson);

public enum IntakeReceiptResult
{
    Received,
    Duplicate,
    Conflict
}
