namespace Pirloverflow.SaaS.Children.Domain;

public sealed class Letter
{
    private Letter(
        Guid letterId,
        Guid requestId,
        Guid childReference,
        int seasonYear,
        string childName,
        string childEmail,
        string originalText,
        IReadOnlyList<RegisteredWish> wishes)
    {
        LetterId = letterId;
        RequestId = requestId;
        ChildReference = childReference;
        SeasonYear = seasonYear;
        ChildName = childName;
        ChildEmail = childEmail;
        OriginalText = originalText;
        Wishes = wishes;
    }

    public Guid LetterId { get; }

    public Guid RequestId { get; }

    public Guid ChildReference { get; }

    public int SeasonYear { get; }

    public string ChildName { get; }

    public string ChildEmail { get; }

    public string OriginalText { get; }

    public IReadOnlyList<RegisteredWish> Wishes { get; }

    public static Letter Register(
        Guid requestId,
        int seasonYear,
        string childName,
        string childEmail,
        string originalText,
        IEnumerable<(string OriginalText, string? OriginalQuantityText)> wishes)
    {
        ArgumentNullException.ThrowIfNull(wishes);
        if (requestId == Guid.Empty)
        {
            throw new ArgumentException("A request identifier is required.", nameof(requestId));
        }

        if (seasonYear is < 1 or > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(seasonYear));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(childName);
        ArgumentException.ThrowIfNullOrWhiteSpace(childEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalText);
        var entries = wishes.ToArray();
        if (entries.Length == 0)
        {
            throw new ArgumentException("At least one declared wish is required.", nameof(wishes));
        }

        if (entries.Any(wish => string.IsNullOrWhiteSpace(wish.OriginalText)))
        {
            throw new ArgumentException("Each declared wish must retain nonblank original text.", nameof(wishes));
        }

        return new Letter(
            Guid.NewGuid(),
            requestId,
            Guid.NewGuid(),
            seasonYear,
            childName,
            childEmail,
            originalText,
            entries.Select((wish, index) =>
                new RegisteredWish(Guid.NewGuid(), index + 1, wish.OriginalText, wish.OriginalQuantityText))
                .ToArray());
    }
}
