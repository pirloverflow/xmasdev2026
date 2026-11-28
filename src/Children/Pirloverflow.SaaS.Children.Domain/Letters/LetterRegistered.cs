namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed record LetterRegistered(
    Guid RequestId,
    Guid ChildReference,
    LetterId LetterId,
    int SeasonYear,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    DateTimeOffset SubmittedAtUtc,
    int StreamVersion);
