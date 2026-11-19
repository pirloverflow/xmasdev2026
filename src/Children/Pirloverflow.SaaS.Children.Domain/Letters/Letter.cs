using Muflone.Core;

namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed class Letter : AggregateRoot
{
    private LetterId _letterId = null!;

    private Letter()
    {
        Register<LetterSubmitted>(Apply);
    }

    public LetterId LetterId => _letterId;

    public string ChildName { get; private set; } = string.Empty;

    public string ChildEmail { get; private set; } = string.Empty;

    public string OriginalText { get; private set; } = string.Empty;

    public DateTimeOffset SubmittedAtUtc { get; private set; }

    public static Letter Submit(
        LetterId letterId,
        string childName,
        string childEmail,
        string originalText,
        DateTimeOffset submittedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(letterId);
        Validate(childName, childEmail, originalText);
        if (submittedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("SubmittedAtUtc must have a UTC offset.", nameof(submittedAtUtc));
        }

        var letter = new Letter
        {
            _letterId = letterId,
            Id = letterId
        };
        letter.RaiseEvent(new LetterSubmitted(letterId, childName, childEmail, originalText, submittedAtUtc));
        return letter;
    }

    public static Letter Rehydrate(LetterSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Validate(snapshot.ChildName, snapshot.ChildEmail, snapshot.OriginalText);
        if (snapshot.Version != 1 || snapshot.SubmittedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("The letter snapshot is invalid.", nameof(snapshot));
        }

        return new Letter
        {
            _letterId = snapshot.LetterId,
            Id = snapshot.LetterId,
            ChildName = snapshot.ChildName,
            ChildEmail = snapshot.ChildEmail,
            OriginalText = snapshot.OriginalText,
            SubmittedAtUtc = snapshot.SubmittedAtUtc,
            Version = snapshot.Version
        };
    }

    private static void Validate(string childName, string childEmail, string originalText)
    {
        if (string.IsNullOrWhiteSpace(childName))
        {
            throw new ArgumentException("A child name is required.", nameof(childName));
        }

        if (string.IsNullOrWhiteSpace(childEmail)
            || !System.Net.Mail.MailAddress.TryCreate(childEmail, out var address)
            || !string.Equals(address.Address, childEmail, StringComparison.Ordinal))
        {
            throw new ArgumentException("A valid child email is required.", nameof(childEmail));
        }

        if (string.IsNullOrWhiteSpace(originalText))
        {
            throw new ArgumentException("Letter text is required.", nameof(originalText));
        }
    }

    private void Apply(LetterSubmitted @event)
    {
        ChildName = @event.ChildName;
        ChildEmail = @event.ChildEmail;
        OriginalText = @event.OriginalText;
        SubmittedAtUtc = @event.SubmittedAtUtc;
    }
}

public sealed record LetterSnapshot(
    LetterId LetterId,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    DateTimeOffset SubmittedAtUtc,
    int Version);
