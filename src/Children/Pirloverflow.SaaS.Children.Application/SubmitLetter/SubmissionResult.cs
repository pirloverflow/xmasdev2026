using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed record SubmissionResult(
    SubmissionResultKind Kind,
    Guid RequestId,
    LetterId? LetterId,
    Guid? EventId,
    DateTimeOffset? SubmittedAtUtc,
    IReadOnlyDictionary<string, string[]>? Errors = null);

public enum SubmissionResultKind
{
    Registered,
    Replay,
    Conflict,
    RolledBack,
    Unknown,
    Invalid,
    TooLarge
}
