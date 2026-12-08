using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using System.Globalization;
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
        Console.WriteLine($"EventId: {@event.MessageId} - AggregateId: {@event.AggregateId.Value}");
        return Task.CompletedTask;
    }

    private static ChildrenRegistrationV3 Validate(ChildrenLetterSubmitted @event)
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
        ChildrenLetterSubmitted @event,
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
                nameof(ChildrenLetterSubmitted),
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
