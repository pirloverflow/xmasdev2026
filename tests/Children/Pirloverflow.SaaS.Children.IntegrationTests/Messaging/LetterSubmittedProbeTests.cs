using System.Text;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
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
        var first = new CesEventSegment(fixture.LogicalId, 0, false, fixture.CesData[..firstSplit]);
        var middle = new CesEventSegment(fixture.LogicalId, 1, false, fixture.CesData[firstSplit..secondSplit]);
        var final = new CesEventSegment(fixture.LogicalId, 2, true, fixture.CesData[secondSplit..]);
        var reassembler = new CesChangeEventReassembler();

        Assert.Null(reassembler.Add(final));
        Assert.Null(reassembler.Add(first));
        Assert.Null(reassembler.Add(first));
        var received = Assert.IsType<LetterSubmittedEvent>(reassembler.Add(middle));

        Assert.Equal(fixture.EventId, received.EventId);
        Assert.Equal(fixture.LetterId, received.LetterId);
        Assert.Equal(fixture.RequestId, received.RequestId);
        Assert.Equal(fixture.PayloadJson, received.PayloadJson);

        Assert.Null(reassembler.Add(first));
        Assert.Null(reassembler.Add(middle));
        var replay = Assert.IsType<LetterSubmittedEvent>(reassembler.Add(final));
        Assert.Equal(received, replay);
        reassembler.ThrowIfIncomplete();
    }

    [Fact]
    public void Incomplete_logical_message_is_reported_without_echoing_payload_data()
    {
        const string privateMarker = "synthetic-private-marker";
        var fixture = CreateFixture(privateMarker);
        var reassembler = new CesChangeEventReassembler();

        Assert.Null(reassembler.Add(new CesEventSegment(fixture.LogicalId, 0, false, fixture.CesData[..8])));
        var exception = Assert.Throws<InvalidDataException>(reassembler.ThrowIfIncomplete);

        Assert.DoesNotContain(privateMarker, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("source", "not-sql")]
    [InlineData("operation", "UPD")]
    [InlineData("type", "com.microsoft.SQL.CES.DML.V2")]
    public void Rejects_unsupported_CES_envelopes(string propertyName, string value)
    {
        var fixture = CreateFixture();
        var body = CreateEnvelope(fixture.LogicalId, 0, true, fixture.CesData, propertyName, value);

        var exception = Assert.Throws<InvalidDataException>(() =>
            CesChangeEventReassembler.Parse(Encoding.UTF8.GetBytes(body)));

        Assert.DoesNotContain(fixture.PayloadMarker, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_CES_source_with_an_unapproved_table_schema()
    {
        var fixture = CreateFixture(tableName: "ChildrenLetters");
        var reassembler = new CesChangeEventReassembler();
        var segment = new CesEventSegment(fixture.LogicalId, 0, true, fixture.CesData);

        var exception = Assert.Throws<InvalidDataException>(() => reassembler.Add(segment));

        Assert.DoesNotContain(fixture.PayloadMarker, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_an_unrecognized_CES_column_schema()
    {
        var fixture = CreateFixture(firstColumnName: "UnrecognizedEventId");
        var reassembler = new CesChangeEventReassembler();

        var exception = Assert.Throws<InvalidDataException>(() =>
            reassembler.Add(new CesEventSegment(fixture.LogicalId, 0, true, fixture.CesData)));

        Assert.DoesNotContain(fixture.PayloadMarker, exception.Message, StringComparison.Ordinal);
    }

    private static ProbeFixture CreateFixture(
        string payloadMarker = "solo-dati-sintetici",
        string tableName = "ChildrenIntegrationEvents",
        string firstColumnName = "EventId")
    {
        var eventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var letterId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var requestId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        const string logicalId = "00000001:00000001:0001";
        var occurredAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        var payloadJson = Encoding.UTF8.GetString(new IntegrationEventSerializer().Serialize(
            new ChildrenLetterSubmittedV1(
                eventId,
                occurredAt,
                letterId,
                requestId,
                new ChildrenLetterSubmittedData(
                    "Bambino Sintetico",
                    "sintetico@example.invalid",
                    payloadMarker))).PayloadUtf8.Span);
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
            EventType = ChildrenLetterSubmittedV1.EventType,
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
        return new ProbeFixture(logicalId, eventId, letterId, requestId, occurredAt, payloadJson, data, payloadMarker);
    }

    private static object Column(string name, string type, int index) => new { name, type, index };

    private static string CreateEnvelope(
        string logicalId,
        int segmentIndex,
        bool finalSegment,
        string data,
        string changedProperty,
        string changedValue)
    {
        var envelope = new Dictionary<string, object>
        {
            ["specversion"] = "1.0",
            ["type"] = "com.microsoft.SQL.CES.DML.V1",
            ["source"] = "/",
            ["id"] = Guid.NewGuid().ToString("D"),
            ["logicalid"] = logicalId,
            ["datacontenttype"] = "application/json",
            ["operation"] = "INS",
            ["segmentindex"] = segmentIndex,
            ["finalsegment"] = finalSegment,
            ["data"] = data
        };
        envelope[changedProperty] = changedValue;
        return JsonSerializer.Serialize(envelope);
    }

    private sealed record ProbeFixture(
        string LogicalId,
        Guid EventId,
        Guid LetterId,
        Guid RequestId,
        DateTimeOffset OccurredAt,
        string PayloadJson,
        string CesData,
        string PayloadMarker);
}
