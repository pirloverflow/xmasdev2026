using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ISubmissionEventSerializer
{
    SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent);
}

public interface IIntegrationEventSerializer : ISubmissionEventSerializer
{
    SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV2 integrationEvent);
}

public sealed record SerializedIntegrationEvent(
    ReadOnlyMemory<byte> PayloadUtf8,
    string? TraceParent,
    string? TraceState);
