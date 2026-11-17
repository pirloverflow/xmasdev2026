using System.Text.Json.Serialization;

namespace Pirloverflow.SaaS.SantaClaus.IntegrationEvents;

public static class IntegrationEventSourcesV1
{
    public const string Children = "urn:pirloverflow:saas:children";
    public const string SantaClaus = "urn:pirloverflow:saas:santaclaus";
    public const string Elves = "urn:pirloverflow:saas:elves";
    public const string Reindeer = "urn:pirloverflow:saas:reindeer";
}

public static class IntegrationEventTypesV1
{
    public const string ChildrenLetterSubmitted = "children.letter-submitted.v2";
    public const string SantaLetterEvaluated = "santaclaus.letter-evaluated.v1";
    public const string SantaWishApproved = "santaclaus.wish-approved.v1";
    public const string ElvesFulfillmentProgressed = "elves.fulfillment-progressed.v1";
    public const string ReindeerShipmentProgressed = "reindeer.shipment-progressed.v1";
}

public sealed record CloudEventV1<TData>(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("time")] DateTimeOffset Time,
    [property: JsonPropertyName("correlationid")] Guid CorrelationId,
    [property: JsonPropertyName("causationid")] Guid CausationId,
    [property: JsonPropertyName("data")] TData Data,
    [property: JsonPropertyName("traceparent")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? TraceParent = null,
    [property: JsonPropertyName("tracestate")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? TraceState = null)
{
    [JsonPropertyName("specversion")]
    public string SpecVersion => "1.0";

    [JsonPropertyName("datacontenttype")]
    public string DataContentType => "application/json";
}

public sealed record SantaLetterEvaluatedV1(
    Guid LetterId,
    Guid EvaluationId,
    int InputRevision,
    IReadOnlyList<EvaluatedWishV1> Wishes);

public sealed record EvaluatedWishV1(Guid WishId, bool ReviewRequired);

public sealed record SantaWishApprovedV1(
    Guid LetterId,
    Guid WishId,
    Guid ChildReference,
    Guid DecisionId,
    int ApprovalVersion,
    GiftV1 ApprovedGift,
    int Quantity,
    DateTimeOffset ApprovedAtUtc,
    string Reason,
    Guid SantaActorId,
    bool IsAlternative,
    string? QuantityExceptionReason,
    string? LateApprovalReason);

public sealed record GiftV1(string Description, string? CatalogItemId);

public sealed record ElvesFulfillmentProgressedV1(
    Guid LetterId,
    Guid WishId,
    Guid ChildReference,
    Guid ApprovalDecisionId,
    string ProducerStreamId,
    long ProducerSequence,
    Guid PredecessorEventId,
    string Stage,
    Guid? PackageId,
    string ActorId,
    string ActorRole);

public sealed record ReindeerShipmentProgressedV1(
    Guid LetterId,
    Guid WishId,
    Guid ChildReference,
    Guid ApprovalDecisionId,
    string ProducerStreamId,
    long ProducerSequence,
    Guid PredecessorEventId,
    string Stage,
    Guid PackageId,
    string ActorId,
    string ActorRole,
    Guid? LoadingEventId = null,
    bool? DeliveryConfirmed = null);
