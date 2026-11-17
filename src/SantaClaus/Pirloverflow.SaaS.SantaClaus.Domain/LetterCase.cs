using Muflone.Core;

namespace Pirloverflow.SaaS.SantaClaus.Domain;

public sealed class LetterCase : AggregateRoot
{
    private readonly List<RegisteredWish> _wishes = [];

    private LetterCase()
    {
        Register<LetterCaseRegistered>(Apply);
    }

    public LetterId LetterId { get; private set; }

    public ChildReference ChildReference { get; private set; }

    public int SeasonYear { get; private set; }

    public string ChildName { get; private set; } = string.Empty;

    public string ChildEmail { get; private set; } = string.Empty;

    public string OriginalText { get; private set; } = string.Empty;

    public DateTimeOffset SubmittedAtUtc { get; private set; }

    public DateTimeOffset ReceivedAtUtc { get; private set; }

    public IReadOnlyList<RegisteredWish> Wishes => _wishes;

    public static LetterCase Register(
        LetterId letterId,
        ChildReference childReference,
        int seasonYear,
        string childName,
        string childEmail,
        string originalText,
        DateTimeOffset submittedAtUtc,
        DateTimeOffset receivedAtUtc,
        IReadOnlyList<RegisteredWish> wishes)
    {
        ArgumentNullException.ThrowIfNull(wishes);
        if (letterId.Value == Guid.Empty || childReference.Value == Guid.Empty)
        {
            throw new ArgumentException("Source-assigned letter and child reference identifiers are required.");
        }

        if (seasonYear is < 1 or > 9999 || wishes.Count == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seasonYear));
        }

        var @case = new LetterCase();
        @case.RaiseEvent(new LetterCaseRegistered(
            letterId,
            childReference,
            seasonYear,
            childName,
            childEmail,
            originalText,
            submittedAtUtc,
            receivedAtUtc,
            wishes));
        return @case;
    }

    public static LetterCase Restore(
        LetterId letterId,
        int aggregateVersion,
        ChildReference childReference,
        int seasonYear,
        string childName,
        string childEmail,
        string originalText,
        DateTimeOffset submittedAtUtc,
        DateTimeOffset receivedAtUtc,
        IReadOnlyList<RegisteredWish> wishes)
    {
        var @case = new LetterCase
        {
            Id = new LetterCaseDomainId(letterId.Value.ToString("D")),
            Version = aggregateVersion,
            LetterId = letterId,
            ChildReference = childReference,
            SeasonYear = seasonYear,
            ChildName = childName,
            ChildEmail = childEmail,
            OriginalText = originalText,
            SubmittedAtUtc = submittedAtUtc,
            ReceivedAtUtc = receivedAtUtc
        };
        @case._wishes.AddRange(wishes);
        return @case;
    }

    private void Apply(LetterCaseRegistered registered)
    {
        Id = new LetterCaseDomainId(registered.LetterId.Value.ToString("D"));
        LetterId = registered.LetterId;
        ChildReference = registered.ChildReference;
        SeasonYear = registered.SeasonYear;
        ChildName = registered.ChildName;
        ChildEmail = registered.ChildEmail;
        OriginalText = registered.OriginalText;
        SubmittedAtUtc = registered.SubmittedAtUtc;
        ReceivedAtUtc = registered.ReceivedAtUtc;
        _wishes.AddRange(registered.Wishes);
    }

    private sealed record LetterCaseRegistered(
        LetterId LetterId,
        ChildReference ChildReference,
        int SeasonYear,
        string ChildName,
        string ChildEmail,
        string OriginalText,
        DateTimeOffset SubmittedAtUtc,
        DateTimeOffset ReceivedAtUtc,
        IReadOnlyList<RegisteredWish> Wishes);

    private sealed class LetterCaseDomainId(string value) : DomainId(value);
}
