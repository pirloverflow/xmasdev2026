using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public static class ChildrenEventPayloadValidator
{
    private const string Source = "urn:pirloverflow:saas:children";

    public static bool IsValid(IntegrationEventRecord integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return integrationEvent.EventType switch
        {
            "children.letter-submitted.v1" => IsValidV1(integrationEvent),
            "children.letter-submitted.v2" => IsValidV2(integrationEvent),
            "children.letter-submitted.v3" => IsValidV3(integrationEvent),
            _ => false
        };
    }

    private static bool IsValidV1(IntegrationEventRecord integrationEvent)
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

    private static bool IsValidV2(IntegrationEventRecord integrationEvent)
    {
        try
        {
            using var document = JsonDocument.Parse(integrationEvent.PayloadUtf8);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !HasOnlyProperties(
                    root,
                    "specversion",
                    "id",
                    "source",
                    "type",
                    "subject",
                    "time",
                    "datacontenttype",
                    "correlationid",
                    "causationid",
                    "traceparent",
                    "tracestate",
                    "data")
                || !TryGetString(root, "specversion", out var specVersion)
                || specVersion != "1.0"
                || !TryGetGuid(root, "id", out var eventId)
                || eventId != integrationEvent.EventId
                || !TryGetString(root, "source", out var source)
                || source != Source
                || !TryGetString(root, "type", out var eventType)
                || eventType != integrationEvent.EventType
                || !TryGetString(root, "subject", out var subject)
                || !TryGetDateTimeOffset(root, "time", out var occurredAt)
                || occurredAt != integrationEvent.OccurredAtUtc
                || occurredAt.Offset != TimeSpan.Zero
                || integrationEvent.OccurredAtUtc.Offset != TimeSpan.Zero
                || !TryGetString(root, "datacontenttype", out var dataContentType)
                || dataContentType != "application/json"
                || !TryGetGuid(root, "correlationid", out var correlationId)
                || correlationId != integrationEvent.LetterId
                || !TryGetGuid(root, "causationid", out var causationId)
                || causationId != integrationEvent.RequestId
                || subject != $"letters/{integrationEvent.LetterId:D}"
                || !TryGetOptionalString(root, "traceparent", out var traceParent)
                || !TryGetOptionalString(root, "tracestate", out var traceState)
                || traceParent != integrationEvent.TraceParent
                || traceState != integrationEvent.TraceState
                || (traceParent is not null && !System.Diagnostics.ActivityContext.TryParse(traceParent, traceState, out _))
                || !TryGetProperty(root, "data", JsonValueKind.Object, out var data)
                || !IsValidRegistration(data, integrationEvent.LetterId, integrationEvent.RequestId, requireSeasonYear: true))
            {
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsValidV3(IntegrationEventRecord integrationEvent)
    {
        try
        {
            using var document = JsonDocument.Parse(integrationEvent.PayloadUtf8);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !HasOnlyProperties(
                    root,
                    "specversion",
                    "id",
                    "source",
                    "type",
                    "subject",
                    "time",
                    "datacontenttype",
                    "correlationid",
                    "causationid",
                    "traceparent",
                    "tracestate",
                    "data")
                || !TryGetString(root, "specversion", out var specVersion)
                || specVersion != "1.0"
                || !TryGetGuid(root, "id", out var eventId)
                || eventId != integrationEvent.EventId
                || !TryGetString(root, "source", out var source)
                || source != Source
                || !TryGetString(root, "type", out var eventType)
                || eventType != integrationEvent.EventType
                || !TryGetString(root, "subject", out var subject)
                || !TryGetDateTimeOffset(root, "time", out var occurredAt)
                || occurredAt != integrationEvent.OccurredAtUtc
                || occurredAt.Offset != TimeSpan.Zero
                || integrationEvent.OccurredAtUtc.Offset != TimeSpan.Zero
                || !TryGetString(root, "datacontenttype", out var dataContentType)
                || dataContentType != "application/json"
                || !TryGetGuid(root, "correlationid", out var correlationId)
                || correlationId != integrationEvent.LetterId
                || !TryGetGuid(root, "causationid", out var causationId)
                || causationId != integrationEvent.RequestId
                || subject != $"letters/{integrationEvent.LetterId:D}"
                || !TryGetOptionalString(root, "traceparent", out var traceParent)
                || !TryGetOptionalString(root, "tracestate", out var traceState)
                || traceParent != integrationEvent.TraceParent
                || traceState != integrationEvent.TraceState
                || (traceParent is not null && !System.Diagnostics.ActivityContext.TryParse(traceParent, traceState, out _))
                || !TryGetProperty(root, "data", JsonValueKind.Object, out var data)
                || !IsValidRegistration(data, integrationEvent.LetterId, integrationEvent.RequestId, requireSeasonYear: false))
            {
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsValidRegistration(
        JsonElement data,
        Guid expectedLetterId,
        Guid expectedRequestId,
        bool requireSeasonYear)
    {
        var allowedProperties = requireSeasonYear
            ? new[] { "letterId", "requestId", "childReference", "seasonYear", "childName", "childEmail", "originalText", "wishes" }
            : new[] { "letterId", "requestId", "childReference", "childName", "childEmail", "originalText", "wishes" };
        if (!HasOnlyProperties(data, allowedProperties)
            || !TryGetGuid(data, "letterId", out var letterId)
            || letterId != expectedLetterId
            || !TryGetGuid(data, "requestId", out var requestId)
            || requestId != expectedRequestId
            || !TryGetGuid(data, "childReference", out var childReference)
            || childReference == Guid.Empty
            || (requireSeasonYear
                && (!TryGetInt32(data, "seasonYear", out var seasonYear)
                    || seasonYear is < 1 or > 9999))
            || !TryGetNonBlankString(data, "childName", out _)
            || !TryGetNonBlankString(data, "childEmail", out _)
            || !TryGetNonBlankString(data, "originalText", out _)
            || !TryGetProperty(data, "wishes", JsonValueKind.Array, out var wishes))
        {
            return false;
        }

        var index = 0;
        var wishIds = new HashSet<Guid>();
        foreach (var wish in wishes.EnumerateArray())
        {
            index++;
            if (wish.ValueKind != JsonValueKind.Object
                || !HasOnlyProperties(wish, "wishId", "ordinal", "originalText", "originalQuantityText")
                || !TryGetGuid(wish, "wishId", out var wishId)
                || wishId == Guid.Empty
                || !wishIds.Add(wishId)
                || !TryGetInt32(wish, "ordinal", out var ordinal)
                || ordinal != index
                || !TryGetNonBlankString(wish, "originalText", out _)
                || !TryGetRequiredNullableString(wish, "originalQuantityText"))
            {
                return false;
            }
        }

        return index > 0;
    }

    private static bool HasOnlyProperties(JsonElement element, params string[] allowedProperties)
    {
        var allowed = new HashSet<string>(allowedProperties, StringComparer.Ordinal);
        return element.EnumerateObject().All(property => allowed.Contains(property.Name));
    }

    private static bool TryGetProperty(
        JsonElement element,
        string name,
        JsonValueKind valueKind,
        out JsonElement value)
    {
        if (element.TryGetProperty(name, out value) && value.ValueKind == valueKind)
        {
            return true;
        }

        value = default;
        return false;
    }

    private static bool TryGetGuid(JsonElement element, string name, out Guid value)
    {
        value = Guid.Empty;
        return element.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.String
            && Guid.TryParse(property.GetString(), out value);
    }

    private static bool TryGetInt32(JsonElement element, string name, out int value)
    {
        value = 0;
        return element.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out value);
    }

    private static bool TryGetNonBlankString(JsonElement element, string name, out string value) =>
        TryGetString(element, name, out value) && !string.IsNullOrWhiteSpace(value);

    private static bool TryGetOptionalString(JsonElement element, string name, out string? value)
    {
        value = null;
        if (!element.TryGetProperty(name, out var property))
        {
            return true;
        }

        if (property.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (property.ValueKind == JsonValueKind.String)
        {
            value = property.GetString();
            return true;
        }

        return false;
    }

    private static bool TryGetRequiredNullableString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var property)
        && (property.ValueKind is JsonValueKind.Null or JsonValueKind.String);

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

    private static bool TryGetDateTimeOffset(JsonElement element, string propertyName, out DateTimeOffset value)
    {
        value = default;
        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(
                property.GetString(),
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out value);
    }
}
