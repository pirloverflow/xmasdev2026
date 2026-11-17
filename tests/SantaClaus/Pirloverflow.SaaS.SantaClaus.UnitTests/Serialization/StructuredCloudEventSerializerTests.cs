using System.Text.Json;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Serialization;
using Pirloverflow.SaaS.SantaClaus.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.UnitTests.Serialization;

public sealed class StructuredCloudEventSerializerTests
{
    [Fact]
    public void Serialize_preserves_wire_names_and_omits_absent_trace_metadata()
    {
        var correlationId = Guid.NewGuid();
        var integrationEvent = new CloudEventV1<SantaLetterEvaluatedV1>(
            Guid.NewGuid(),
            IntegrationEventSourcesV1.SantaClaus,
            IntegrationEventTypesV1.SantaLetterEvaluated,
            $"letters/{correlationId:D}",
            DateTimeOffset.UtcNow,
            correlationId,
            Guid.NewGuid(),
            new SantaLetterEvaluatedV1(Guid.NewGuid(), Guid.NewGuid(), 1, []));

        var serialized = new StructuredCloudEventSerializer().Serialize(integrationEvent);
        using var document = JsonDocument.Parse(serialized.PayloadUtf8);

        Assert.Equal("1.0", document.RootElement.GetProperty("specversion").GetString());
        Assert.Equal(IntegrationEventTypesV1.SantaLetterEvaluated, document.RootElement.GetProperty("type").GetString());
        Assert.True(document.RootElement.TryGetProperty("correlationid", out _));
        Assert.False(document.RootElement.TryGetProperty("traceparent", out _));
        Assert.False(document.RootElement.TryGetProperty("tracestate", out _));
        Assert.Null(serialized.TraceParent);
        Assert.Null(serialized.TraceState);
    }

    [Fact]
    public void Serialize_rejects_noncanonical_source_and_trace_parent()
    {
        var correlationId = Guid.NewGuid();
        var validEvent = new CloudEventV1<SantaLetterEvaluatedV1>(
            Guid.NewGuid(),
            IntegrationEventSourcesV1.SantaClaus,
            IntegrationEventTypesV1.SantaLetterEvaluated,
            $"letters/{correlationId:D}",
            DateTimeOffset.UtcNow,
            correlationId,
            Guid.NewGuid(),
            new SantaLetterEvaluatedV1(Guid.NewGuid(), Guid.NewGuid(), 1, []));
        var serializer = new StructuredCloudEventSerializer();

        Assert.Throws<ArgumentException>(() =>
            serializer.Serialize(validEvent with { Source = IntegrationEventSourcesV1.Children }));
        Assert.Throws<ArgumentException>(() =>
            serializer.Serialize(validEvent with
            {
                TraceParent = "00-0123456789abcdef0123456789abcdef-0123456789abcdef-01"
            }));
    }
}
