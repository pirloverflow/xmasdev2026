using Muflone.CustomTypes;
using Muflone.Messages.Events;

namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed class LetterRegistered : DomainEvent
{
    public LetterRegistered(
        Guid requestId,
        Guid childReference,
        LetterId letterId,
        string childName,
        string childEmail,
        string originalText,
        DateTimeOffset submittedAtUtc,
        int streamVersion)
        : base(letterId, Guid.NewGuid())
    {
        RequestId = requestId;
        ChildReference = childReference;
        LetterId = letterId;
        ChildName = childName;
        ChildEmail = childEmail;
        OriginalText = originalText;
        SubmittedAtUtc = submittedAtUtc;
        StreamVersion = streamVersion;
        Headers.CorrelationId = requestId;
        Headers.When = new When(submittedAtUtc.UtcDateTime);
        Version = streamVersion;
    }

    public Guid RequestId { get; }

    public Guid ChildReference { get; }

    public new LetterId AggregateId
    {
        get => (LetterId)base.AggregateId;
        init => base.AggregateId = value;
    }

    public LetterId LetterId { get; }

    public string ChildName { get; }

    public string ChildEmail { get; }

    public string OriginalText { get; }

    public DateTimeOffset SubmittedAtUtc { get; }

    public int StreamVersion { get; }
}
