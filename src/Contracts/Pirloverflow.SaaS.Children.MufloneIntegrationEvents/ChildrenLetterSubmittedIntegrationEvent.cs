using Muflone.Core;
using Muflone.CustomTypes;
using Muflone.Messages.Events;

namespace Pirloverflow.SaaS.Children.IntegrationEvents;

public sealed class ChildrenLetterSubmittedIntegrationEvent : IntegrationEvent
{
    public ChildrenLetterSubmittedIntegrationEvent(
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

public sealed class ChildrenLetterIntegrationId(string value) : DomainId(value);
