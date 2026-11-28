using System.Text;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.IntegrationTests.Messaging;

public sealed class LetterSubmittedProbeTests
{
    [Fact]
    public void Reassembles_out_of_order_segments_and_ignores_duplicate_segments_and_replays()
    {
        var fixture = CreateFixture();
        var firstSplit = fixture.CesData.Length / 3;
        var secondSplit = firstSplit * 2;
        var first = Segment(0, false, fixture.CesData[..firstSplit], 1);
        var middle = Segment(1, false, fixture.CesData[firstSplit..secondSplit], 2);
        var final = Segment(2, true, fixture.CesData[secondSplit..], 3);
        var reassembler = new CesChangeEventReassembler();

        Assert.Null(reassembler.Add(final));
        Assert.Null(reassembler.Add(first));
        Assert.Null(reassembler.Add(first with { SequenceNumber = 4 }));
        var reassembled = Assert.IsType<CesReassembledMessage>(reassembler.Add(middle));
        var received = new CesApplicationEventReader("saas").Read(reassembled);

        Assert.Equal(fixture.Event.EventId, received.EventId);
        Assert.Equal(fixture.Event.Data.LetterId, received.LetterId);
        Assert.Equal(fixture.Event.Data.RequestId, received.RequestId);
        Assert.Equal(fixture.PayloadJson, Encoding.UTF8.GetString(received.PayloadUtf8));

        Assert.Null(reassembler.Add(first));
        Assert.Null(reassembler.Add(middle));
        var replay = Assert.IsType<CesReassembledMessage>(reassembler.Add(final));
        var replayedEvent = new CesApplicationEventReader("saas").Read(replay);
        Assert.Equal(received.EventId, replayedEvent.EventId);
        Assert.Equal(received.PayloadUtf8, replayedEvent.PayloadUtf8);
        reassembler.ThrowIfIncomplete();
    }

    [Fact]
    public void Incomplete_logical_message_is_reported_without_echoing_payload_data()
    {
        var fixture = CreateFixture("synthetic-private-marker");
        var reassembler = new CesChangeEventReassembler();

        Assert.Null(reassembler.Add(Segment(0, false, fixture.CesData[..8], 1)));
        var exception = Assert.Throws<InvalidDataException>(reassembler.ThrowIfIncomplete);

        Assert.DoesNotContain("synthetic-private-marker", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("source", "not-sql")]
    [InlineData("operation", "UPD")]
    [InlineData("type", "com.microsoft.SQL.CES.DML.V2")]
    public void Rejects_unsupported_CES_envelopes(string propertyName, string value)
    {
        var fixture = CreateFixture();
        var body = CreateEnvelope(fixture.CesData, propertyName, value);

        var exception = Assert.Throws<InvalidDataException>(() =>
            CesChangeEventReassembler.Parse(Encoding.UTF8.GetBytes(body), 0));

        Assert.DoesNotContain(fixture.PayloadMarker, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Reader_rejects_an_unapproved_CES_table_or_column_schema()
    {
        var wrongTable = CreateFixture(tableName: "ChildrenLetters");
        var tableException = Assert.Throws<InvalidDataException>(() =>
            new CesApplicationEventReader("saas").Read(
                new CesReassembledMessage("logical", wrongTable.CesData, [1])));
        Assert.DoesNotContain(wrongTable.PayloadMarker, tableException.Message, StringComparison.Ordinal);

        var wrongColumn = CreateFixture(firstColumnName: "UnrecognizedEventId");
        var columnException = Assert.Throws<InvalidDataException>(() =>
            new CesApplicationEventReader("saas").Read(
                new CesReassembledMessage("logical", wrongColumn.CesData, [2])));
        Assert.DoesNotContain(wrongColumn.PayloadMarker, columnException.Message, StringComparison.Ordinal);
    }

    private static ProbeFixture CreateFixture(
        string payloadMarker = "synthetic-only",
        string tableName = "ChildrenIntegrationEvents",
        string firstColumnName = "EventId")
    {
        var eventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var letterId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var requestId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var occurredAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        var integrationEvent = new ChildrenLetterSubmittedV2(
            eventId,
            occurredAt,
            new ChildrenRegistrationV2(
                letterId,
                requestId,
                Guid.NewGuid(),
                2026,
                "Bambino Sintetico",
                "sintetico@example.invalid",
                payloadMarker,
                [new RegisteredWishV2(Guid.NewGuid(), 1, "un desiderio", null)]));
        var payloadJson = Encoding.UTF8.GetString(
            new ChildrenIntegrationEventSerializer().Serialize(integrationEvent).PayloadUtf8.Span);
        var columns = new[]
        {
            Column(firstColumnName, "uniqueidentifier", 0),
            Column("LetterId", "uniqueidentifier", 1),
            Column("RequestId", "uniqueidentifier", 2),
            Column("EventType", "nvarchar(128)", 3),
            Column("OccurredAtUtc", "datetimeoffset", 4),
            Column("PayloadJson", "nvarchar(max)", 5),
            Column("TraceParent", "nvarchar(256)", 6),
            Column("TraceState", "nvarchar(512)", 7)
        };
        var current = JsonSerializer.Serialize(new
        {
            EventId = eventId.ToString("D"),
            LetterId = letterId.ToString("D"),
            RequestId = requestId.ToString("D"),
            EventType = ChildrenLetterSubmittedV2.EventType,
            OccurredAtUtc = occurredAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            PayloadJson = payloadJson,
            TraceParent = (string?)null,
            TraceState = (string?)null
        });
        var data = JsonSerializer.Serialize(new
        {
            eventsource = new
            {
                db = "saas",
                schema = "dbo",
                tbl = tableName,
                cols = columns,
                pkkey = new[] { new { columnname = "EventId", value = eventId.ToString("D") } },
                transaction = new
                {
                    commitlsn = "00000001:00000001:0001",
                    beginlsn = "00000001:00000001:0000",
                    sequencenumber = 1,
                    finalevent = false,
                    committime = occurredAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
                }
            },
            eventrow = new { old = "{}", current }
        });
        return new ProbeFixture(integrationEvent, payloadJson, data, payloadMarker);
    }

    private static object Column(string name, string type, int index) => new { name, type, index };

    private static string CreateEnvelope(string data, string changedProperty, string changedValue)
    {
        var envelope = new Dictionary<string, object>
        {
            ["specversion"] = "1.0",
            ["type"] = "com.microsoft.SQL.CES.DML.V1",
            ["source"] = "/",
            ["id"] = Guid.NewGuid().ToString("D"),
            ["logicalid"] = "logical",
            ["datacontenttype"] = "application/json",
            ["operation"] = "INS",
            ["segmentindex"] = 0,
            ["finalsegment"] = true,
            ["data"] = data
        };
        envelope[changedProperty] = changedValue;
        return JsonSerializer.Serialize(envelope);
    }

    private static CesEventSegment Segment(int index, bool final, string data, long sequenceNumber) =>
        new(
            "00000001:00000001:0001",
            Guid.NewGuid().ToString("D"),
            index,
            final,
            data,
            "/",
            "com.microsoft.SQL.CES.DML.V1",
            "INS",
            sequenceNumber);

    private sealed record ProbeFixture(
        ChildrenLetterSubmittedV2 Event,
        string PayloadJson,
        string CesData,
        string PayloadMarker);
}
