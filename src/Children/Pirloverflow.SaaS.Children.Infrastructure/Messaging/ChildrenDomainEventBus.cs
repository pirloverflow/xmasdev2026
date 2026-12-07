using Muflone;
using Muflone.Messages.Events;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class ChildrenDomainEventBus : IEventBus
{
    public Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class, IEvent
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(message);
        return Task.CompletedTask;
    }
}
