using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

public sealed class ChildrenServiceBusHandler(
    ChildrenCloudEventReader reader,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ChildrenServiceBusHandler> logger)
{
    public async Task HandleAsync(ProcessMessageEventArgs args)
    {
        var message = args.Message;
        ParsedChildrenLetter parsed;
        try
        {
            if (!string.Equals(message.ContentType, "application/cloudevents+json", StringComparison.OrdinalIgnoreCase))
            {
                throw new ChildrenCloudEventException("invalid_content_type");
            }
            parsed = reader.Read(message.Body.ToMemory());
            if (!string.Equals(message.MessageId, parsed.EventId.ToString("D"), StringComparison.OrdinalIgnoreCase))
            {
                throw new ChildrenCloudEventException("invalid_message_id");
            }
        }
        catch (ChildrenCloudEventException exception)
        {
            logger.LogWarning("Invalid Children message at sequence {SequenceNumber}: {Code}.",
                message.SequenceNumber, exception.SafeErrorCode);
            await args.DeadLetterMessageAsync(message, exception.SafeErrorCode, cancellationToken: args.CancellationToken);
            return;
        }

        var registration = parsed.Registration;
        var received = new ReceivedRegistration(
            parsed.EventId, parsed.OccurredAtUtc, timeProvider.GetUtcNow(),
            registration.LetterId, registration.RequestId, registration.ChildReference,
            registration.ChildName, registration.ChildEmail, registration.OriginalText,
            registration.Wishes.Select(wish => new ReceivedWish(wish.WishId, wish.Ordinal,
                wish.OriginalText, wish.OriginalQuantityText)).ToArray(),
            parsed.RegistrationHash, parsed.PayloadHash, parsed.TraceParent, parsed.TraceState,
            "ServiceBus", args.FullyQualifiedNamespace, args.EntityPath, null, message.SequenceNumber,
            parsed.RegistrationVersion, parsed.EventType);

        await using var scope = scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ReceiveLetterHandler>();
        var result = await handler.HandleAsync(received, args.CancellationToken);
        if (result == IntakeReceiptResult.Conflict)
        {
            logger.LogWarning("Conflicting Children event {EventId} moved to dead letter.", parsed.EventId);
            await args.DeadLetterMessageAsync(message, "registration_conflict", cancellationToken: args.CancellationToken);
            return;
        }

        await args.CompleteMessageAsync(message, args.CancellationToken);
    }
}
