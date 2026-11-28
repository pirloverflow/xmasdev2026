namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ILetterEventStore
{
    Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredLetterDomainEvent>> ReadStreamAsync(
        Guid letterId,
        CancellationToken cancellationToken);

    Task<LetterRegistrationCommitOutcome> CommitRegistrationAsync(
        LetterRegistrationCommit registration,
        CancellationToken cancellationToken);
}

public sealed record LetterRegistrationCommit(
    Guid DomainEventId,
    Guid LetterId,
    Guid RequestId,
    Guid ChildReference,
    int SeasonYear,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    DateTimeOffset SubmittedAtUtc,
    Guid PlannedIntegrationEventId,
    string RequestBodyHash,
    string? TraceParent,
    string? TraceState,
    string AnalysisRevision = "initial");

public sealed record LetterRegistrationReceipt(
    Guid RequestId,
    Guid LetterId,
    DateTimeOffset SubmittedAtUtc,
    string? RequestBodyHash,
    string ChildName,
    string ChildEmail,
    string OriginalText);

public sealed record StoredLetterDomainEvent(
    Guid DomainEventId,
    Guid LetterId,
    Guid RequestId,
    int StreamVersion,
    string EventType,
    int SchemaVersion,
    DateTimeOffset OccurredAtUtc,
    string PayloadJson,
    string? TraceParent,
    string? TraceState);

public enum LetterRegistrationCommitOutcome
{
    Registered,
    Replay,
    Conflict,
    RolledBack,
    Unknown,
    TooLarge
}
