using Microsoft.Extensions.Logging;
using Muflone;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

public class LetterRegisteredForIntegrationEventHandler(IEventBus eventBus,
    ILoggerFactory loggerFactory) 
    : DomainEventHandlerAsync<LetterRegistered>(loggerFactory)
{
    public override async Task HandleAsync(LetterRegistered @event, CancellationToken cancellationToken = new ())
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        var message = new ChildrenLetterSubmitted(
            Guid.CreateVersion7(), new DateTimeOffset(DateTime.UtcNow), 
            new ChildrenRegistrationV3(new Guid(@event.AggregateId.Value),
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                @event.ChildName,
                @event.ChildEmail,
                @event.OriginalText,
                new List<RegisteredWishV2>
                {
                    new (Guid.CreateVersion7(), 1, @event.OriginalText, "1"),
                    new (Guid.CreateVersion7(), 2, @event.OriginalText, "1")
                }
                ));
        await eventBus.PublishAsync(message, cancellationToken);
    }
}