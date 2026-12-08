using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

public sealed class ChildrenLetterSubmittedIntegrationEventHandler(
    ILoggerFactory loggerFactory)
    : IntegrationEventHandlerAsync<ChildrenLetterSubmitted>(loggerFactory)
{
    public override Task HandleAsync(
        ChildrenLetterSubmitted @event,
        CancellationToken cancellationToken = default)
    {
        // Create a SQL Table to use as ReadModel for SantaClaus Web App
        Console.WriteLine($"EventId: {@event.MessageId} - AggregateId: {@event.AggregateId.Value}");
        return Task.CompletedTask;
    }
}
