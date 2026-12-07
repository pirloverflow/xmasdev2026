using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

public sealed class ChildrenLetterSubmittedIntegrationEventHandler(
    ILoggerFactory loggerFactory,
    ReceiveLetterHandler receiveLetterHandler,
    TimeProvider timeProvider)
    : IntegrationEventHandlerAsync<ChildrenLetterSubmittedIntegrationEvent>(loggerFactory)
{
    public override async Task HandleAsync(
        ChildrenLetterSubmittedIntegrationEvent @event,
        CancellationToken cancellationToken = default)
    {
        var data = Validate(@event);
        var registration = new ReceivedRegistration(
            @event.MessageId,
            @event.OccurredAtUtc,
            timeProvider.GetUtcNow(),
            data.LetterId,
            data.RequestId,
            data.ChildReference,
            data.ChildName,
            data.ChildEmail,
            data.OriginalText,
            data.Wishes
                .OrderBy(wish => wish.Ordinal)
                .Select(wish => new ReceivedWish(
                    wish.WishId,
                    wish.Ordinal,
                    wish.OriginalText,
                    wish.OriginalQuantityText))
                .ToArray(),
            ChildrenReceiptHashes.ComputeRegistrationHash(data),
            ChildrenReceiptHashes.ComputeMuflonePayloadHash(
                @event.MessageId,
                @event.OccurredAtUtc,
                data),
            null,
            null,
            "MufloneServiceBus",
            null,
            typeof(ChildrenLetterSubmittedIntegrationEvent).Name.ToLowerInvariant(),
            null,
            null,
            @event.Version,
            ChildrenLetterSubmittedV3.EventType);

        IntakeReceiptResult result;
        try
        {
            result = await receiveLetterHandler.HandleAsync(registration, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (IsDatabaseFailure(exception)
            || exception is TimeoutException or InvalidOperationException)
        {
            throw new InvalidOperationException("intake_processing_failed");
        }

        if (result is not (IntakeReceiptResult.Received or IntakeReceiptResult.Duplicate))
        {
            throw new InvalidDataException(
                result == IntakeReceiptResult.Conflict ? "registration_conflict" : "unsupported_intake_result");
        }
    }

    private static ChildrenRegistrationV3 Validate(ChildrenLetterSubmittedIntegrationEvent @event)
    {
        if (@event.Version != 3
            || @event.MessageId == Guid.Empty
            || @event.OccurredAtUtc.Offset != TimeSpan.Zero
            || @event.Data is null)
        {
            throw Invalid("invalid_event");
        }

        var data = @event.Data;
        if (data.LetterId == Guid.Empty
            || data.RequestId == Guid.Empty
            || data.ChildReference == Guid.Empty
            || @event.AggregateId is null
            || !Guid.TryParse(@event.AggregateId.Value, out var aggregateId)
            || aggregateId != data.LetterId
            || !HasConsistentHeaders(@event, data))
        {
            throw Invalid("invalid_event_identity");
        }

        if (string.IsNullOrWhiteSpace(data.ChildName)
            || string.IsNullOrWhiteSpace(data.ChildEmail)
            || !new EmailAddressAttribute().IsValid(data.ChildEmail)
            || string.IsNullOrWhiteSpace(data.OriginalText)
            || data.Wishes is null
            || data.Wishes.Count == 0
            || data.Wishes.Any(wish => wish is null))
        {
            throw Invalid("invalid_registration");
        }

        var orderedWishes = data.Wishes.OrderBy(wish => wish.Ordinal).ToArray();
        if (orderedWishes.Any(wish => wish.WishId == Guid.Empty || string.IsNullOrWhiteSpace(wish.OriginalText))
            || orderedWishes.Select(wish => wish.WishId).Distinct().Count() != orderedWishes.Length
            || orderedWishes.Where((wish, index) => wish.Ordinal != index + 1).Any())
        {
            throw Invalid("invalid_registration");
        }

        return data;
    }

    private static bool HasConsistentHeaders(
        ChildrenLetterSubmittedIntegrationEvent @event,
        ChildrenRegistrationV3 data)
    {
        var standards = @event.Headers?.Standards;
        if (standards is null
            || !standards.TryGetValue("CorrelationId", out var correlationId)
            || !Guid.TryParse(correlationId, out var parsedCorrelationId)
            || parsedCorrelationId != data.RequestId
            || !standards.TryGetValue("AggregateType", out var aggregateType)
            || !string.Equals(
                aggregateType,
                nameof(ChildrenLetterSubmittedIntegrationEvent),
                StringComparison.Ordinal)
            || !standards.TryGetValue("When", out var when)
            || !long.TryParse(when, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks))
        {
            return false;
        }

        return ticks == @event.OccurredAtUtc.UtcDateTime.Ticks;
    }

    private static InvalidDataException Invalid(string errorCode) => new(errorCode);

    private static bool IsDatabaseFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            if (current is DbException)
            {
                return true;
            }
        }

        return false;
    }
}
