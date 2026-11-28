namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ILetterAnalysisWorkStore
{
    Task<LetterAnalysisWork?> ClaimNextAsync(
        string analysisRevision,
        DateTimeOffset nowUtc,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken);

    Task<LetterAnalysisCommitOutcome> CompleteAsync(
        LetterAnalysisCompletion completion,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);

    Task<LetterAnalysisCommitOutcome> DiscardAsync(
        LetterAnalysisWork work,
        string reason,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);

    Task<LetterAnalysisCommitOutcome> ScheduleRetryAsync(
        LetterAnalysisWork work,
        string safeErrorCode,
        DateTimeOffset? retryAtUtc,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);

    Task<int> ReopenBlockedAsync(string analysisRevision, CancellationToken cancellationToken);
}

public sealed record LetterAnalysisWork(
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
    string AnalysisRevision,
    int AttemptCount,
    Guid LeaseId,
    DateTimeOffset LeaseUntilUtc,
    ReadOnlyMemory<byte> RowVersion,
    string? TraceParent = null,
    string? TraceState = null);

public enum LetterAnalysisState
{
    Pending,
    Leased,
    RetryWaiting,
    Blocked,
    Completed,
    Discarded
}

public sealed record RegisteredWish(
    Guid WishId,
    Guid LetterId,
    int Ordinal,
    string OriginalText,
    string? OriginalQuantityText);

public sealed record LetterAnalysisCompletion(
    LetterAnalysisWork Work,
    IReadOnlyList<RegisteredWish> Wishes,
    DateTimeOffset IntegrationEventOccurredAtUtc,
    ReadOnlyMemory<byte> PayloadUtf8,
    string? TraceParent,
    string? TraceState);

public enum LetterAnalysisCommitOutcome
{
    Completed,
    Discarded,
    RetryScheduled,
    Blocked,
    LeaseLost,
    Unknown
}
