namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed record LetterSubmitted(
    LetterId LetterId,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    DateTimeOffset SubmittedAtUtc);
