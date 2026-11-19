using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ISubmissionStore
{
    Task<StoredSubmission?> FindByRequestIdAsync(Guid requestId, CancellationToken cancellationToken);

    Task<SubmissionCommitOutcome> CommitAsync(SubmissionCommit submission, CancellationToken cancellationToken);
}

public sealed record StoredSubmission(
    Guid RequestId,
    LetterId LetterId,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    DateTimeOffset SubmittedAtUtc);

public sealed record SubmissionCommit(
    Guid RequestId,
    LetterId LetterId,
    Guid EventId,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    DateTimeOffset SubmittedAtUtc,
    int AggregateVersion,
    ReadOnlyMemory<byte> PayloadUtf8,
    string? TraceParent,
    string? TraceState);

public enum SubmissionCommitOutcome
{
    Registered,
    Replay,
    Conflict,
    RolledBack,
    Unknown
}
