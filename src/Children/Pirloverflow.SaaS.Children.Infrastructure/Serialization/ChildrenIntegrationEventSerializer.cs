using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Infrastructure.Serialization;

public sealed class ChildrenIntegrationEventSerializer : IIntegrationEventSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var envelope = new CloudEventEnvelope<ChildrenLetterSubmittedData>(
            "1.0",
            integrationEvent.EventId,
            "urn:pirloverflow:saas:children",
            ChildrenLetterSubmittedV1.EventType,
            $"letters/{integrationEvent.LetterId:D}",
            integrationEvent.OccurredAt,
            "application/json",
            integrationEvent.LetterId,
            integrationEvent.RequestId,
            null,
            null,
            new ChildrenLetterSubmittedData(
                integrationEvent.Data.ChildName,
                integrationEvent.Data.ChildEmail,
                integrationEvent.Data.OriginalText));
        return SerializeEnvelope(envelope);
    }

    public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV2 integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        if (integrationEvent.EventId == Guid.Empty
            || integrationEvent.CorrelationId == Guid.Empty
            || integrationEvent.CausationId == Guid.Empty
            || integrationEvent.OccurredAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Version 2 CloudEvent identifiers and UTC time are required.", nameof(integrationEvent));
        }

        var activity = Activity.Current;
        var traceParent = integrationEvent.TraceParent ?? activity?.Id;
        var traceState = integrationEvent.TraceState ?? activity?.TraceStateString;
        if (traceParent is not null && !ActivityContext.TryParse(traceParent, traceState, out _))
        {
            throw new ArgumentException("CloudEvent trace metadata must be valid W3C context.", nameof(integrationEvent));
        }

        var envelope = new CloudEventEnvelope<ChildrenRegistrationV2>(
            "1.0",
            integrationEvent.EventId,
            ChildrenLetterSubmittedV2.Source,
            ChildrenLetterSubmittedV2.EventType,
            $"letters/{integrationEvent.Data.LetterId:D}",
            integrationEvent.OccurredAtUtc,
            "application/json",
            integrationEvent.CorrelationId,
            integrationEvent.CausationId,
            traceParent,
            traceState,
            integrationEvent.Data);
        return SerializeEnvelope(envelope);
    }

    private static SerializedIntegrationEvent SerializeEnvelope<TData>(CloudEventEnvelope<TData> envelope)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, SerializerOptions);
        return new SerializedIntegrationEvent(bytes, envelope.TraceParent, envelope.TraceState);
    }

    private sealed record CloudEventEnvelope<TData>(
        [property: JsonPropertyName("specversion")]
        string SpecVersion,
        [property: JsonPropertyName("id")]
        Guid Id,
        [property: JsonPropertyName("source")]
        string Source,
        [property: JsonPropertyName("type")]
        string Type,
        [property: JsonPropertyName("subject")]
        string Subject,
        [property: JsonPropertyName("time")]
        DateTimeOffset Time,
        [property: JsonPropertyName("datacontenttype")]
        string DataContentType,
        [property: JsonPropertyName("correlationid")]
        Guid CorrelationId,
        [property: JsonPropertyName("causationid")]
        Guid CausationId,
        [property: JsonPropertyName("traceparent")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? TraceParent,
        [property: JsonPropertyName("tracestate")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? TraceState,
        [property: JsonPropertyName("data")]
        TData Data);
}
