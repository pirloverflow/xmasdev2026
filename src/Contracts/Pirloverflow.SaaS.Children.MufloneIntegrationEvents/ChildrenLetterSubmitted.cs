using Muflone.CustomTypes;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.MufloneIntegrationEvents;

namespace Pirloverflow.SaaS.Children.IntegrationEvents;

public sealed class ChildrenLetterSubmitted : IntegrationEvent
{
    public ChildrenLetterSubmitted(
        Guid messageId,
        DateTimeOffset occurredAtUtc,
        ChildrenRegistrationV3 data)
        : base(new ChildrenLetterIntegrationId(data.LetterId.ToString("D")), data.RequestId)
    {
        MessageId = messageId;
        OccurredAtUtc = occurredAtUtc;
        Data = data;
        Version = 3;
        Headers.When = new When(occurredAtUtc.UtcDateTime);
    }

    public DateTimeOffset OccurredAtUtc { get; }
    public ChildrenRegistrationV3 Data { get; }
}