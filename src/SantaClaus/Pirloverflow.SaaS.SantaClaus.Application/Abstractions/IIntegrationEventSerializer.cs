using Pirloverflow.SaaS.SantaClaus.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.Application.Abstractions;

public interface IIntegrationEventSerializer
{
    SerializedIntegrationEvent Serialize<TData>(CloudEventV1<TData> integrationEvent);
}

public sealed record SerializedIntegrationEvent(
    ReadOnlyMemory<byte> PayloadUtf8,
    string? TraceParent,
    string? TraceState);
