using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed class IntegrationEventSerializer : IIntegrationEventSerializer
{
    public const int MaximumPayloadBytes = 131072;
    private const string UtcFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("eventId", integrationEvent.EventId.ToString());
            writer.WriteString("type", ChildrenLetterSubmittedV1.EventType);
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteString("occurredAt", FormatUtc(integrationEvent.OccurredAt));
            writer.WriteString("letterId", integrationEvent.LetterId.ToString());
            writer.WriteString("requestId", integrationEvent.RequestId.ToString());
            writer.WriteString("correlationId", integrationEvent.LetterId.ToString());
            writer.WriteString("causationId", integrationEvent.RequestId.ToString());
            writer.WriteStartObject("data");
            writer.WriteString("childName", integrationEvent.Data.ChildName);
            writer.WriteString("childEmail", integrationEvent.Data.ChildEmail);
            writer.WriteString("originalText", integrationEvent.Data.OriginalText);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        if (buffer.Length > MaximumPayloadBytes)
        {
            throw new IntegrationEventTooLargeException();
        }

        var current = Activity.Current;
        var traceParent = current?.Id;
        var traceState = current?.TraceStateString;
        if (!IsValidTraceContext(traceParent, traceState))
        {
            traceParent = null;
            traceState = null;
        }

        return new SerializedIntegrationEvent(buffer.ToArray(), traceParent, traceState);
    }

    private static string FormatUtc(DateTimeOffset value) =>
        value.ToUniversalTime().ToString(UtcFormat, CultureInfo.InvariantCulture);

    private static bool IsValidTraceContext(string? traceParent, string? traceState)
    {
        if (traceParent is null)
        {
            return traceState is null;
        }

        return traceParent.Length <= 256
            && (traceState is null || traceState.Length <= 512)
            && ActivityContext.TryParse(traceParent, traceState, isRemote: true, out _);
    }
}

public sealed class IntegrationEventTooLargeException()
    : Exception("The integration event exceeds the approved transport size.");
