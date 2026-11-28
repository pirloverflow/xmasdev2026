using System.Text;
using Muflone;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class LetterDomainEventSerializerTests
{
    [Fact]
    public void Registered_event_roundtrips_all_original_values()
    {
        const string childName = "  Zoë 雪  ";
        const string childEmail = "synthetic@example.test";
        const string originalText = "  Dear Santa,\r\n雪だるま  ";
        var submittedAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        var letter = Letter.Register(
            new LetterId(Guid.NewGuid().ToString("D")),
            Guid.NewGuid(),
            Guid.NewGuid(),
            2026,
            childName,
            childEmail,
            originalText,
            submittedAt);
        var registered = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));

        var serializer = new LetterDomainEventSerializer();
        var serialized = serializer.Serialize(registered);
        var restored = serializer.Deserialize(
            serialized.EventType,
            serialized.SchemaVersion,
            serialized.PayloadUtf8);

        Assert.Equal(LetterDomainEventSerializer.RegisteredEventType, serialized.EventType);
        Assert.Equal(LetterDomainEventSerializer.RegisteredSchemaVersion, serialized.SchemaVersion);
        Assert.Equal(registered.RequestId, restored.RequestId);
        Assert.Equal(registered.ChildReference, restored.ChildReference);
        Assert.Equal(registered.LetterId, restored.LetterId);
        Assert.Equal(registered.SeasonYear, restored.SeasonYear);
        Assert.Equal(childName, restored.ChildName);
        Assert.Equal(childEmail, restored.ChildEmail);
        Assert.Equal(originalText, restored.OriginalText);
        Assert.Equal(submittedAt, restored.SubmittedAtUtc);
        Assert.Equal(1, restored.StreamVersion);
    }

    [Theory]
    [InlineData("children.letter-registered.v2", 1)]
    [InlineData("children.letter-registered.v1", 2)]
    public void Deserialize_rejects_unknown_event_types_and_schema_versions(string eventType, int schemaVersion)
    {
        var serializer = new LetterDomainEventSerializer();

        Assert.Throws<NotSupportedException>(() =>
            serializer.Deserialize(eventType, schemaVersion, Encoding.UTF8.GetBytes("{}")));
    }

    [Fact]
    public void Deserialize_rejects_invalid_stream_sequence()
    {
        const string payload = """
            {
              "requestId": "e9c88b21-7a8a-4886-a567-4c34aa689738",
              "childReference": "74b43610-bb6d-4c6a-9a9e-7369e5e94649",
              "letterId": "b6c7527f-a7df-48ef-9af0-46f8aa49a217",
              "seasonYear": 2026,
              "childName": "Name",
              "childEmail": "synthetic@example.test",
              "originalText": "Text",
              "submittedAtUtc": "2026-12-24T18:30:00+00:00",
              "streamVersion": 2
            }
            """;
        var serializer = new LetterDomainEventSerializer();

        Assert.Throws<ArgumentException>(() => serializer.Deserialize(
            LetterDomainEventSerializer.RegisteredEventType,
            LetterDomainEventSerializer.RegisteredSchemaVersion,
            Encoding.UTF8.GetBytes(payload)));
    }
}
