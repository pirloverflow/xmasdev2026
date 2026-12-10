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
        var message = new ChildrenLetterSubmitted(
            fact.MessageId, fact.SubmittedAtUtc, ChildrenCloudEvent.CreateRegistration(fact, wishes));

        await eventBus.PublishAsync(message, cancellationToken);
    }
}

public sealed class IntegrationPayloadTooLargeException()
    : Exception("The integration event exceeds the configured body size limit.");
