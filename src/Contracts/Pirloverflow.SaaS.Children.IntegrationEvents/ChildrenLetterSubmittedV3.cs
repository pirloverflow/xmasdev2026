namespace Pirloverflow.SaaS.Children.IntegrationEvents;

public sealed record ChildrenLetterSubmittedV3(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    ChildrenRegistrationV3 Data,
    string? TraceParent = null,
    string? TraceState = null)
{
    public const string EventType = "children.letter-submitted.v3";

    public const string Source = "urn:pirloverflow:saas:children";

    public int SchemaVersion => 3;

    public Guid CorrelationId => Data.LetterId;

    public Guid CausationId => Data.RequestId;
}

public sealed record ChildrenRegistrationV3(
    Guid LetterId,
    Guid RequestId,
    Guid ChildReference,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    IReadOnlyList<RegisteredWishV2> Wishes);
