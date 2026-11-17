namespace Pirloverflow.SaaS.Children.IntegrationEvents;

public sealed record ChildrenLetterSubmittedV2(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    ChildrenRegistrationV2 Data,
    string? TraceParent = null,
    string? TraceState = null)
{
    public const string EventType = "children.letter-submitted.v2";

    public const string Source = "urn:pirloverflow:saas:children";

    public int SchemaVersion => 2;

    public Guid CorrelationId => Data.LetterId;

    public Guid CausationId => Data.RequestId;
}

public sealed record ChildrenRegistrationV2(
    Guid LetterId,
    Guid RequestId,
    Guid ChildReference,
    int SeasonYear,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    IReadOnlyList<RegisteredWishV2> Wishes);

public sealed record RegisteredWishV2(
    Guid WishId,
    int Ordinal,
    string OriginalText,
    string? OriginalQuantityText);
