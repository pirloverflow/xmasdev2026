using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed record SubmissionResult(
    Guid RequestId,
    LetterId LetterId,
    DateTimeOffset SubmittedAtUtc);
