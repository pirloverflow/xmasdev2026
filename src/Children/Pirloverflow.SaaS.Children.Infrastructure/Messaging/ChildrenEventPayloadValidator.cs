using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public static class ChildrenEventPayloadValidator
{
    private const string Source = "urn:pirloverflow:saas:children";

    public static bool IsValid(IntegrationEventRecord integrationEvent)
    {
        try
        {
            using var document = JsonDocument.Parse(integrationEvent.PayloadUtf8);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && TryGetString(root, "id", out var id)
                && Guid.TryParse(id, out var eventId)
                && eventId == integrationEvent.EventId
                && TryGetString(root, "source", out var source)
                && string.Equals(source, Source, StringComparison.Ordinal)
                && TryGetString(root, "type", out var eventType)
                && string.Equals(eventType, integrationEvent.EventType, StringComparison.Ordinal)
                && TryGetString(root, "time", out var time)
                && DateTimeOffset.TryParse(
                    time,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,
                    out var occurredAt)
                && occurredAt == integrationEvent.OccurredAtUtc;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryGetString(JsonElement element, string propertyName, out string value)
    {
        if (element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            && property.GetString() is { } propertyValue)
        {
            value = propertyValue;
            return true;
        }

        value = string.Empty;
        return false;
    }
}
