using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface IIntegrationEventSerializer
{
    SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent);

    SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV2 integrationEvent);
}

public sealed record SerializedIntegrationEvent(
    ReadOnlyMemory<byte> PayloadUtf8,
    string? TraceParent,
    string? TraceState);
