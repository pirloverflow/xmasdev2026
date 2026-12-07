using System.Text;
using Muflone;
using Muflone.Persistence;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class ServiceBusAnalyzedLetterPublisher(IEventBus eventBus, int maxBodyBytes) : IAnalyzedLetterPublisher
{
    public async Task PublishAsync(
        LetterRegistered fact,
        IReadOnlyList<AnalyzedWish> wishes,
        CancellationToken cancellationToken)
    {
        if (maxBodyBytes <= 0)
        {
            throw new InvalidOperationException("The Service Bus body size limit must be positive.");
        }

        var message = new ChildrenLetterSubmittedIntegrationEvent(
            fact.MessageId, fact.SubmittedAtUtc, ChildrenCloudEvent.CreateRegistration(fact, wishes));
        var body = await new Serializer().SerializeAsync(message, cancellationToken);
        if (Encoding.UTF8.GetByteCount(body) > maxBodyBytes)
        {
            throw new IntegrationPayloadTooLargeException();
        }

        await eventBus.PublishAsync(message, cancellationToken);
    }
}

public sealed class IntegrationPayloadTooLargeException()
    : Exception("The integration event exceeds the configured body size limit.");
