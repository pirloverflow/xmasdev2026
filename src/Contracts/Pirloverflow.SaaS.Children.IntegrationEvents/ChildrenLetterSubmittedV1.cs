namespace Pirloverflow.SaaS.Children.IntegrationEvents;

public sealed record ChildrenLetterSubmittedV1(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid LetterId,
    Guid RequestId,
    ChildrenLetterSubmittedData Data)
{
    public const string EventType = "children.letter-submitted.v1";

    public string Type => EventType;

    public int SchemaVersion => 1;

    public Guid CorrelationId => LetterId;

    public Guid CausationId => RequestId;
}

public sealed record ChildrenLetterSubmittedData(
    string ChildName,
    string ChildEmail,
    string OriginalText);
