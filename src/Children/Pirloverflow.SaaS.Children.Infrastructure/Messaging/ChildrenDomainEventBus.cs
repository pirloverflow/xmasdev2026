using Muflone;
using Muflone.Messages.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class ChildrenDomainEventBus(
    IServiceScopeFactory scopeFactory,
    ILogger<ChildrenDomainEventBus> logger) : IEventBus
{
    public async Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class, IEvent
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(message);
        if (message is not LetterRegistered fact)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<LetterRegisteredAnalysisHandler>();
            // Muflone's explicit interface wrapper logs exception details, which may contain letter data.
            await handler.HandleAsync(fact, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError("Letter analysis for event {EventId} failed with {FailureType}.",
                fact.MessageId, exception.GetType().Name);
        }
    }
}
