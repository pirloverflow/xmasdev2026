using System.Text;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

internal sealed record CesTestEvent(
    ChildrenLetterSubmittedV2 Event,
    string PayloadJson,
    string CesData);

internal static class CesTestEventFactory
{
    public static CesTestEvent Create(string database = "saas", string table = "ChildrenIntegrationEvents")
    {
        var eventId = Guid.NewGuid();
        var letterId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var integrationEvent = new ChildrenLetterSubmittedV2(
            eventId,
            new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero),
            new ChildrenRegistrationV2(
                letterId,
                requestId,
                Guid.NewGuid(),
                2026,
                "Zoë 雪",
                "synthetic@example.test",
                "Vorrei due trenini e un libro.",
                [
                    new RegisteredWishV2(Guid.NewGuid(), 1, "due trenini", "due"),
                    new RegisteredWishV2(Guid.NewGuid(), 2, "un libro", "un")
                ]));
        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            specversion = "1.0",
            id = eventId,
            source = ChildrenLetterSubmittedV2.Source,
            type = ChildrenLetterSubmittedV2.EventType,
            subject = $"letters/{letterId:D}",
            time = integrationEvent.OccurredAtUtc,
            datacontenttype = "application/json",
            correlationid = letterId,
            causationid = requestId,
            traceparent = (string?)null,
            tracestate = (string?)null,
            data = integrationEvent.Data
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var payloadJson = Encoding.UTF8.GetString(payloadBytes);
        var current = JsonSerializer.Serialize(new
        {
            EventId = eventId,
            LetterId = letterId,
            RequestId = requestId,
            EventType = ChildrenLetterSubmittedV2.EventType,
            OccurredAtUtc = integrationEvent.OccurredAtUtc,
            PayloadJson = payloadJson,
            TraceParent = (string?)null,
            TraceState = (string?)null
        });
        var columns = new[]
        {
            "EventId",
            "LetterId",
            "RequestId",
            "EventType",
            "OccurredAtUtc",
            "PayloadJson",
            "TraceParent",
            "TraceState"
        };
        var cesData = JsonSerializer.Serialize(new
        {
            eventsource = new
            {
                db = database,
                schema = "dbo",
                tbl = table,
                cols = columns.Select((name, index) => new { type = "nvarchar", index, name })
            },
            eventrow = new { old = string.Empty, current }
        });

        return new CesTestEvent(integrationEvent, payloadJson, cesData);
    }

    public static CesEventSegment Segment(
        string logicalId,
        int segmentIndex,
        bool isFinal,
        string data,
        long sequenceNumber,
        string source = "/",
        string eventType = "com.microsoft.SQL.CES.DML.V1",
        string operation = "INS") =>
        new(
            logicalId,
            $"ces-{logicalId}-{sequenceNumber}",
            segmentIndex,
            isFinal,
            data,
            source,
            eventType,
            operation,
            sequenceNumber);

    public static IReadOnlyList<CesEventSegment> Split(string data, string logicalId, int parts = 2)
    {
        var segments = new List<CesEventSegment>();
        var sliceSize = (int)Math.Ceiling((double)data.Length / parts);
        for (var index = 0; index < parts; index++)
        {
            var start = index * sliceSize;
            if (start >= data.Length)
            {
                break;
            }

            var length = Math.Min(sliceSize, data.Length - start);
            segments.Add(Segment(
                logicalId,
                index,
                index == parts - 1,
                data.Substring(start, length),
                100 + index));
        }

        return segments;
    }
}
