using System.Text;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class CesReassemblerTests
{
    [Fact]
    public void Reassembles_interleaved_out_of_order_segments_and_keeps_identical_duplicates()
    {
        var fixture = CesTestEventFactory.Create();
        var split = fixture.CesData.Length / 2;
        var reassembler = new CesChangeEventReassembler();

        Assert.Null(reassembler.Add(CesTestEventFactory.Segment("a", 1, true, fixture.CesData[split..], 101)));
        Assert.Null(reassembler.Add(CesTestEventFactory.Segment("b", 0, false, "left", 102)));
        Assert.Null(reassembler.Add(CesTestEventFactory.Segment("a", 1, true, fixture.CesData[split..], 103)));
        var completed = reassembler.Add(CesTestEventFactory.Segment("a", 0, false, fixture.CesData[..split], 104));

        Assert.NotNull(completed);
        Assert.Equal(fixture.CesData, completed.Data);
        Assert.Equal(new long[] { 101, 103, 104 }, completed.SequenceNumbers);
        var completedB = reassembler.Add(CesTestEventFactory.Segment("b", 1, true, "right", 105));
        Assert.NotNull(completedB);
        Assert.Equal("leftright", completedB.Data);
    }

    [Fact]
    public void Rejects_conflicting_segments_and_final_markers()
    {
        var reassembler = new CesChangeEventReassembler();
        Assert.Null(reassembler.Add(CesTestEventFactory.Segment("same", 0, false, "a", 1)));
        Assert.Throws<InvalidDataException>(() =>
            reassembler.Add(CesTestEventFactory.Segment("same", 0, false, "different", 2)));

        var finalReassembler = new CesChangeEventReassembler();
        Assert.Null(finalReassembler.Add(CesTestEventFactory.Segment("final", 1, true, "b", 1)));
        Assert.Throws<InvalidDataException>(() =>
            finalReassembler.Add(CesTestEventFactory.Segment("final", 2, true, "c", 2)));

        var sourceConflict = new CesChangeEventReassembler();
        Assert.Null(sourceConflict.Add(CesTestEventFactory.Segment("source", 0, false, "a", 1)));
        Assert.Throws<InvalidDataException>(() =>
            sourceConflict.Add(CesTestEventFactory.Segment("source", 1, true, "b", 2, source: "/unexpected")));
        Assert.Throws<InvalidDataException>(sourceConflict.ThrowIfIncomplete);
    }

    [Fact]
    public void Enforces_group_buffer_and_timeout_limits()
    {
        var groups = new CesChangeEventReassembler(maximumIncompleteGroups: 1);
        Assert.Null(groups.Add(CesTestEventFactory.Segment("first", 0, false, "a", 1)));
        Assert.Throws<InvalidDataException>(() =>
            groups.Add(CesTestEventFactory.Segment("second", 0, false, "b", 2)));

        var buffer = new CesChangeEventReassembler(maximumBufferedBytes: 2);
        Assert.Throws<InvalidDataException>(() =>
            buffer.Add(CesTestEventFactory.Segment("large", 0, false, "abc", 1)));

        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var timed = new CesChangeEventReassembler(
            timeout: TimeSpan.FromSeconds(120),
            timeProvider: clock);
        Assert.Null(timed.Add(CesTestEventFactory.Segment("slow", 0, false, "a", 1)));
        clock.Advance(TimeSpan.FromSeconds(121));
        Assert.Throws<InvalidDataException>(() =>
            timed.Add(CesTestEventFactory.Segment("other", 0, false, "b", 2)));
    }

    [Fact]
    public void Duplicate_segment_metadata_is_bounded_and_rejected_sequences_are_not_recorded()
    {
        var reassembler = new CesChangeEventReassembler(maximumBufferedBytes: 2);

        Assert.Null(reassembler.Add(CesTestEventFactory.Segment("bounded", 0, false, "a", 1)));
        Assert.Null(reassembler.Add(CesTestEventFactory.Segment("bounded", 0, false, "a", 2)));
        Assert.Throws<InvalidDataException>(() =>
            reassembler.Add(CesTestEventFactory.Segment("bounded", 0, false, "a", 3)));

        var completed = reassembler.Add(CesTestEventFactory.Segment("bounded", 1, true, string.Empty, 4));

        Assert.NotNull(completed);
        Assert.Equal("a", completed.Data);
        Assert.Equal(new long[] { 1, 2, 4 }, completed.SequenceNumbers);
    }

    [Fact]
    public void Parses_only_supported_ces_insert_envelopes()
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            specversion = "1.0",
            id = "ces-id",
            source = "/",
            type = "com.microsoft.SQL.CES.DML.V1",
            operation = "INS",
            datacontenttype = "application/json",
            logicalid = "logical",
            segmentindex = 0,
            finalsegment = true,
            data = "data"
        });

        var segment = CesChangeEventReassembler.Parse(body, 3);

        Assert.Equal("logical", segment.LogicalId);
        Assert.Equal(3, segment.SequenceNumber);
        Assert.True(segment.FinalSegment);

        var unsupported = body.ToArray();
        var wrongOperation = Encoding.UTF8.GetString(unsupported).Replace("\"INS\"", "\"UPD\"", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() =>
            CesChangeEventReassembler.Parse(Encoding.UTF8.GetBytes(wrongOperation), 4));
        var wrongSource = Encoding.UTF8.GetString(body).Replace("\"source\":\"/\"", "\"source\":\"/unexpected\"", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() =>
            CesChangeEventReassembler.Parse(Encoding.UTF8.GetBytes(wrongSource), 5));
        var legacyType = Encoding.UTF8.GetString(body).Replace(
            "com.microsoft.SQL.CES.DML.V1",
            "com.microsoft.SQL.CES.DML.V2",
            StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() =>
            CesChangeEventReassembler.Parse(Encoding.UTF8.GetBytes(legacyType), 6));
    }

    [Fact]
    public void Reader_preserves_the_v2_payload_and_rejects_wrong_table_database_or_legacy_event()
    {
        var fixture = CesTestEventFactory.Create();
        var reader = new CesApplicationEventReader("saas");
        var parsed = reader.Read(new CesReassembledMessage("logical", fixture.CesData, [10]));

        Assert.Equal(fixture.Event.EventId, parsed.EventId);
        Assert.Equal(fixture.Event.Data.LetterId, parsed.LetterId);
        Assert.Equal(Encoding.UTF8.GetBytes(fixture.PayloadJson), parsed.PayloadUtf8);

        var wrongDatabase = CesTestEventFactory.Create(database: "other");
        Assert.Throws<InvalidDataException>(() =>
            reader.Read(new CesReassembledMessage("logical", wrongDatabase.CesData, [11])));

        var wrongTable = CesTestEventFactory.Create(table: "OtherEvents");
        Assert.Throws<InvalidDataException>(() =>
            reader.Read(new CesReassembledMessage("logical", wrongTable.CesData, [12])));

        var legacyData = fixture.CesData.Replace(
            "children.letter-submitted.v2",
            "children.letter-submitted.v1",
            StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() =>
            reader.Read(new CesReassembledMessage("logical", legacyData, [13])));
    }

    private sealed class ManualTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan amount) => _utcNow += amount;
    }
}
