namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed record SubmissionResult(
    SubmissionResultKind Kind,
    Guid RequestId,
    Guid? LetterId,
    Guid? EventId,
    DateTimeOffset? SubmittedAtUtc);

public enum SubmissionResultKind
{
    Registered,
    Replay,
    Conflict,
    RolledBack,
    Unknown
}
