using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pirloverflow.SaaS.SantaClaus.Application.Abstractions;
using Pirloverflow.SaaS.SantaClaus.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Serialization;

public sealed class StructuredCloudEventSerializer : IIntegrationEventSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public SerializedIntegrationEvent Serialize<TData>(CloudEventV1<TData> integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        Validate(integrationEvent);

        return new SerializedIntegrationEvent(
            JsonSerializer.SerializeToUtf8Bytes(integrationEvent, SerializerOptions),
            integrationEvent.TraceParent,
            integrationEvent.TraceState);
    }

    private static void Validate<TData>(CloudEventV1<TData> integrationEvent)
    {
        if (integrationEvent.Id == Guid.Empty
            || integrationEvent.CorrelationId == Guid.Empty
            || integrationEvent.CausationId == Guid.Empty)
        {
            throw new ArgumentException("CloudEvent identifiers must be non-empty GUIDs.", nameof(integrationEvent));
        }

        if (integrationEvent.Time.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("CloudEvent time must be UTC.", nameof(integrationEvent));
        }

        var expectedSource = integrationEvent.Type switch
        {
            IntegrationEventTypesV1.ChildrenLetterSubmitted => IntegrationEventSourcesV1.Children,
            IntegrationEventTypesV1.SantaLetterEvaluated or IntegrationEventTypesV1.SantaWishApproved =>
                IntegrationEventSourcesV1.SantaClaus,
            IntegrationEventTypesV1.ElvesFulfillmentProgressed => IntegrationEventSourcesV1.Elves,
            IntegrationEventTypesV1.ReindeerShipmentProgressed => IntegrationEventSourcesV1.Reindeer,
            _ => throw new ArgumentException("CloudEvent type is not a supported versioned integration contract.", nameof(integrationEvent))
        };

        if (!string.Equals(integrationEvent.Source, expectedSource, StringComparison.Ordinal)
            || !string.Equals(
                integrationEvent.Subject,
                $"letters/{integrationEvent.CorrelationId:D}",
                StringComparison.Ordinal))
        {
            throw new ArgumentException("CloudEvent source or subject is not canonical for its contract.", nameof(integrationEvent));
        }

        if (integrationEvent.TraceState is not null && integrationEvent.TraceParent is null)
        {
            throw new ArgumentException("W3C tracestate requires a valid traceparent.", nameof(integrationEvent));
        }

        if (integrationEvent.TraceParent is not null
            && (!IsCanonicalTraceParent(integrationEvent.TraceParent)
                || !ActivityContext.TryParse(integrationEvent.TraceParent, integrationEvent.TraceState, out _)))
        {
            throw new ArgumentException("CloudEvent trace metadata is not valid W3C trace context.", nameof(integrationEvent));
        }
    }

    private static bool IsCanonicalTraceParent(string traceParent)
    {
        if (traceParent.Length != 55 || traceParent[2] != '-' || traceParent[35] != '-' || traceParent[52] != '-')
        {
            return false;
        }

        for (var index = 0; index < traceParent.Length; index++)
        {
            if (index is 2 or 35 or 52)
            {
                continue;
            }

            if (traceParent[index] is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return traceParent.AsSpan(0, 2).SequenceEqual("ff");
    }
}
