using Muflone.Core;

namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed class Letter : AggregateRoot
{
    private LetterId _letterId = null!;

    private Letter()
    {
        Register<LetterSubmitted>(Apply);
        Register<LetterRegistered>(Apply);
    }

    public LetterId LetterId => _letterId;

    public string ChildName { get; private set; } = string.Empty;

    public string ChildEmail { get; private set; } = string.Empty;

    public string OriginalText { get; private set; } = string.Empty;

    public DateTimeOffset SubmittedAtUtc { get; private set; }

    public Guid RequestId { get; private set; }

    public Guid ChildReference { get; private set; }

    public int SeasonYear { get; private set; }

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

    public static Letter Register(
        LetterId letterId,
        Guid requestId,
        Guid childReference,
        int seasonYear,
        string childName,
        string childEmail,
        string originalText,
        DateTimeOffset submittedAtUtc)
    {
        ValidateRegisteredIdentity(letterId, requestId, childReference, seasonYear, submittedAtUtc);
        Validate(childName, childEmail, originalText);

        var letter = new Letter
        {
            _letterId = letterId,
            Id = letterId
        };
        letter.RaiseEvent(new LetterRegistered(
            requestId,
            childReference,
            letterId,
            seasonYear,
            childName,
            childEmail,
            originalText,
            submittedAtUtc,
            1));
        return letter;
    }

    public static Letter Rehydrate(IEnumerable<object> stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var events = stream.ToArray();
        if (events.Length != 1 || events[0] is not LetterRegistered registered)
        {
            throw new ArgumentException("The letter stream contains an unsupported event.", nameof(stream));
        }

        ValidateRegisteredIdentity(
            registered.LetterId,
            registered.RequestId,
            registered.ChildReference,
            registered.SeasonYear,
            registered.SubmittedAtUtc);
        Validate(registered.ChildName, registered.ChildEmail, registered.OriginalText);
        if (registered.StreamVersion != 1)
        {
            throw new ArgumentException("The letter stream sequence is invalid.", nameof(stream));
        }

        var letter = new Letter
        {
            _letterId = registered.LetterId,
            Id = registered.LetterId
        };
        letter.Apply(registered);
        letter.Version = registered.StreamVersion;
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

    private static void ValidateRegisteredIdentity(
        LetterId letterId,
        Guid requestId,
        Guid childReference,
        int seasonYear,
        DateTimeOffset submittedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(letterId);
        if (!Guid.TryParse(letterId.Value, out var letterValue) || letterValue == Guid.Empty)
        {
            throw new ArgumentException("A non-empty letter identifier is required.", nameof(letterId));
        }

        if (requestId == Guid.Empty)
        {
            throw new ArgumentException("A non-empty request identifier is required.", nameof(requestId));
        }

        if (childReference == Guid.Empty)
        {
            throw new ArgumentException("A non-empty child reference is required.", nameof(childReference));
        }

        if (seasonYear is < 1 or > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(seasonYear));
        }

        if (submittedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("SubmittedAtUtc must have a UTC offset.", nameof(submittedAtUtc));
        }
    }

    private void Apply(LetterSubmitted @event)
    {
        ChildName = @event.ChildName;
        ChildEmail = @event.ChildEmail;
        OriginalText = @event.OriginalText;
        SubmittedAtUtc = @event.SubmittedAtUtc;
    }

    private void Apply(LetterRegistered @event)
    {
        _letterId = @event.LetterId;
        Id = @event.AggregateId;
        RequestId = @event.RequestId;
        ChildReference = @event.ChildReference;
        SeasonYear = @event.SeasonYear;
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
