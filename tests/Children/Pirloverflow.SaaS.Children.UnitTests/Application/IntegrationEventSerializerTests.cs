using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class IntegrationEventSerializerTests
{
    [Fact]
    public void Serialize_writes_v2_cloud_event_with_original_data_and_w3c_trace()
    {
        var eventId = Guid.NewGuid();
        var letterId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        const string traceParent = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";
        const string traceState = "vendor=value";
        var integrationEvent = new ChildrenLetterSubmittedV2(
            eventId,
            new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero),
            new ChildrenRegistrationV2(
                letterId,
                requestId,
                Guid.NewGuid(),
                2026,
                "  Zoë 雪  ",
                "synthetic@example.test",
                "  Original 雪 text  ",
                [
                    new RegisteredWishV2(Guid.NewGuid(), 1, "due trenini", "due"),
                    new RegisteredWishV2(Guid.NewGuid(), 2, "un libro", "un")
                ]),
            traceParent,
            traceState);

        var serialized = new ChildrenIntegrationEventSerializer().Serialize(integrationEvent);
        using var document = JsonDocument.Parse(serialized.PayloadUtf8);
        var root = document.RootElement;
        var data = root.GetProperty("data");
        var wishes = data.GetProperty("wishes").EnumerateArray().ToArray();

        Assert.Equal(eventId, root.GetProperty("id").GetGuid());
        Assert.Equal(ChildrenLetterSubmittedV2.Source, root.GetProperty("source").GetString());
        Assert.Equal(ChildrenLetterSubmittedV2.EventType, root.GetProperty("type").GetString());
        Assert.Equal(letterId, root.GetProperty("correlationid").GetGuid());
        Assert.Equal(requestId, root.GetProperty("causationid").GetGuid());
        Assert.Equal(traceParent, root.GetProperty("traceparent").GetString());
        Assert.Equal(traceState, root.GetProperty("tracestate").GetString());
        Assert.False(root.TryGetProperty("schemaVersion", out _));
        Assert.False(root.TryGetProperty("metadata", out _));
        Assert.Equal(letterId, data.GetProperty("letterId").GetGuid());
        Assert.Equal(requestId, data.GetProperty("requestId").GetGuid());
        Assert.Equal("  Zoë 雪  ", data.GetProperty("childName").GetString());
        Assert.Equal("synthetic@example.test", data.GetProperty("childEmail").GetString());
        Assert.Equal("  Original 雪 text  ", data.GetProperty("originalText").GetString());
        Assert.Equal(new[] { 1, 2 }, wishes.Select(wish => wish.GetProperty("ordinal").GetInt32()));
        Assert.Equal(new[] { "due trenini", "un libro" },
            wishes.Select(wish => wish.GetProperty("originalText").GetString()));
        Assert.Equal(new[] { "due", "un" },
            wishes.Select(wish => wish.GetProperty("originalQuantityText").GetString()));
        Assert.Equal(traceParent, serialized.TraceParent);
        Assert.Equal(traceState, serialized.TraceState);
    }

    [Fact]
    public void Serialize_accepts_131072_utf8_bytes_and_rejects_the_next_byte()
    {
        var serializer = new IntegrationEventSerializer();
        var payloadAtLimit = CreateEventAtSerializedSize(serializer, IntegrationEventSerializer.MaximumPayloadBytes);

        var serialized = serializer.Serialize(payloadAtLimit);

        Assert.Equal(131072, serialized.PayloadUtf8.Length);
        var oneByteOver = payloadAtLimit with
        {
            Data = payloadAtLimit.Data with { OriginalText = payloadAtLimit.Data.OriginalText + "a" }
        };
        Assert.Throws<IntegrationEventTooLargeException>(() => serializer.Serialize(oneByteOver));
    }

    private static ChildrenLetterSubmittedV1 CreateEventAtSerializedSize(
        IntegrationEventSerializer serializer,
        int targetSize)
    {
        var integrationEvent = new ChildrenLetterSubmittedV1(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero),
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            new ChildrenLetterSubmittedData("Bambino", "bambino@example.invalid", string.Empty));

        const string escapedUnicode = "雪\"\\";
        var lower = 0;
        var upper = targetSize;
        while (lower < upper)
        {
            var candidateLength = lower + ((upper - lower + 1) / 2);
            var candidateText = string.Concat(Enumerable.Repeat(escapedUnicode, candidateLength));
            var candidate = integrationEvent with
            {
                Data = integrationEvent.Data with { OriginalText = candidateText }
            };
            var withinLimit = false;
            try
            {
                withinLimit = serializer.Serialize(candidate).PayloadUtf8.Length <= targetSize;
            }
            catch (IntegrationEventTooLargeException)
            {
            }

            if (withinLimit)
            {
                lower = candidateLength;
            }
            else
            {
                upper = candidateLength - 1;
            }
        }

        var escapedText = string.Concat(Enumerable.Repeat(escapedUnicode, lower));
        var escapedEvent = integrationEvent with
        {
            Data = integrationEvent.Data with { OriginalText = escapedText }
        };
        var paddingLength = targetSize - serializer.Serialize(escapedEvent).PayloadUtf8.Length;
        return integrationEvent with
        {
            Data = integrationEvent.Data with
            {
                OriginalText = escapedText + new string('a', paddingLength)
            }
        };
    }
}
