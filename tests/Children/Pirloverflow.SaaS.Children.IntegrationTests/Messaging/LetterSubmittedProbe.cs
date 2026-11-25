using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;
using Azure.Messaging.EventHubs.Consumer;

namespace Pirloverflow.SaaS.Children.IntegrationTests.Messaging;

public sealed class LetterSubmittedProbe : IAsyncDisposable
{
    public const string EventHubName = "children-letter-submitted-v1";
    public const string ConsumerGroup = "children-probe";
    public const string ActivitySourceName = "Pirloverflow.SaaS.Children.TestProbe";

    private static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    private readonly EventHubConsumerClient _consumer;
    private readonly CesChangeEventReassembler _reassembler = new();
    private readonly Channel<LetterSubmittedEvent> _events = Channel.CreateUnbounded<LetterSubmittedEvent>();
    private readonly ConcurrentDictionary<Guid, LetterSubmittedEvent> _uniqueEvents = new();
    private readonly CancellationTokenSource _stop = new();
    private Task[] _readers = [];
    private int _readingStarted;
    private int _deliveryCount;
    private TaskCompletionSource<bool> _deliveryChanged = NewSignal();

    private LetterSubmittedProbe(
        EventHubConsumerClient consumer,
        IReadOnlyDictionary<string, long> initialSequenceNumbers,
        IReadOnlyDictionary<string, string?> initialOffsets)
    {
        _consumer = consumer;
        InitialSequenceNumbers = initialSequenceNumbers;
        InitialOffsets = initialOffsets;
    }

    public IReadOnlyDictionary<string, long> InitialSequenceNumbers { get; }

    public IReadOnlyDictionary<string, string?> InitialOffsets { get; }

    public int DeliveryCount => Volatile.Read(ref _deliveryCount);

    public int UniqueEventCount => _uniqueEvents.Count;

    public static async Task<LetterSubmittedProbe> StartAsync(
        string connectionString,
        CancellationToken cancellationToken = default) =>
        await StartCoreAsync(connectionString, startReading: true, cancellationToken);

    public static async Task<LetterSubmittedProbe> StartPausedAsync(
        string connectionString,
        CancellationToken cancellationToken = default) =>
        await StartCoreAsync(connectionString, startReading: false, cancellationToken);

    public void StartReading()
    {
        if (Interlocked.CompareExchange(ref _readingStarted, 1, 0) != 0)
        {
            throw new InvalidOperationException("The CES probe is already reading.");
        }

        _readers = InitialSequenceNumbers
            .Select(pair => ReadPartitionAsync(
                pair.Key,
                pair.Value < 0
                    ? EventPosition.Earliest
                    : EventPosition.FromSequenceNumber(pair.Value, isInclusive: false)))
            .ToArray();
    }

    private static async Task<LetterSubmittedProbe> StartCoreAsync(
        string connectionString,
        bool startReading,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The test Event Hubs receiver connection string is required.");
        }

        var consumer = new EventHubConsumerClient(
            ConsumerGroup,
            connectionString,
            EventHubName);
        var ownershipTransferred = false;
        try
        {
            var partitionIds = await consumer.GetPartitionIdsAsync(cancellationToken);
            if (partitionIds.Length == 0)
            {
                throw new InvalidOperationException("The test Event Hub does not expose any partitions.");
            }

            var initialSequenceNumbers = new Dictionary<string, long>(StringComparer.Ordinal);
            var initialOffsets = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var partitionId in partitionIds)
            {
                var properties = await consumer.GetPartitionPropertiesAsync(partitionId, cancellationToken);
                initialSequenceNumbers.Add(
                    partitionId,
                    properties.IsEmpty ? -1 : properties.LastEnqueuedSequenceNumber);
                initialOffsets.Add(partitionId, properties.IsEmpty ? null : properties.LastEnqueuedOffsetString);
            }

            var probe = new LetterSubmittedProbe(
                consumer,
                new ReadOnlyDictionary<string, long>(initialSequenceNumbers),
                new ReadOnlyDictionary<string, string?>(initialOffsets));
            if (startReading)
            {
                probe.StartReading();
            }

            ownershipTransferred = true;
            return probe;
        }
        finally
        {
            if (!ownershipTransferred)
            {
                await consumer.DisposeAsync();
            }
        }
    }

    public async Task<LetterSubmittedEvent> ReadNextAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            return await _events.Reader.ReadAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            lock (_reassembler)
            {
                _reassembler.ThrowIfIncomplete();
            }

            throw new TimeoutException("No complete Children letter event arrived before the probe timeout.");
        }
    }

    public async Task WaitForDeliveryCountAsync(
        int expectedCount,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            while (DeliveryCount < expectedCount)
            {
                var signal = Volatile.Read(ref _deliveryChanged);
                if (DeliveryCount >= expectedCount)
                {
                    return;
                }

                var completedTask = await Task.WhenAny(signal.Task, _events.Reader.Completion)
                    .WaitAsync(timeoutSource.Token);
                if (completedTask == _events.Reader.Completion)
                {
                    await _events.Reader.Completion;
                    throw new InvalidOperationException("The CES probe stopped before observing all requested deliveries.");
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            lock (_reassembler)
            {
                _reassembler.ThrowIfIncomplete();
            }

            throw new TimeoutException("The expected number of complete CES deliveries was not observed.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await Task.WhenAll(_readers);
        try
        {
            lock (_reassembler)
            {
                _reassembler.ThrowIfIncomplete();
            }
        }
        finally
        {
            await _consumer.DisposeAsync();
            _events.Writer.TryComplete();
            _stop.Dispose();
        }
    }

    private async Task ReadPartitionAsync(string partitionId, EventPosition startingPosition)
    {
        try
        {
            var options = new ReadEventOptions { MaximumWaitTime = TimeSpan.FromSeconds(1) };
            await foreach (var partitionEvent in _consumer.ReadEventsFromPartitionAsync(
                               partitionId,
                               startingPosition,
                               options,
                               _stop.Token))
            {
                var segment = CesChangeEventReassembler.Parse(partitionEvent.Data.EventBody.ToArray());
                LetterSubmittedEvent? completedEvent;
                lock (_reassembler)
                {
                    completedEvent = _reassembler.Add(segment);
                }

                if (completedEvent is null)
                {
                    continue;
                }

                using var activity = ActivitySource.StartActivity("children.ces.probe.receive");
                activity?.SetTag("children.request_id", completedEvent.RequestId.ToString("D"));
                activity?.SetTag("children.letter_id", completedEvent.LetterId.ToString("D"));
                activity?.SetTag("children.event_id", completedEvent.EventId.ToString("D"));
                Interlocked.Increment(ref _deliveryCount);
                var changed = Interlocked.Exchange(ref _deliveryChanged, NewSignal());
                changed.TrySetResult(true);

                if (_uniqueEvents.TryAdd(completedEvent.EventId, completedEvent))
                {
                    await _events.Writer.WriteAsync(completedEvent, _stop.Token);
                }
                else if (_uniqueEvents[completedEvent.EventId].PayloadJson != completedEvent.PayloadJson)
                {
                    throw new InvalidDataException("A repeated CES event ID carried different application data.");
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _events.Writer.TryComplete(exception);
            await _stop.CancelAsync();
        }
    }

    private static TaskCompletionSource<bool> NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}

public sealed record LetterSubmittedEvent(
    Guid EventId,
    Guid LetterId,
    Guid RequestId,
    DateTimeOffset OccurredAtUtc,
    string PayloadJson);

internal sealed class CesChangeEventReassembler
{
    private static readonly HashSet<string> ExpectedColumns =
    [
        "EventId",
        "LetterId",
        "RequestId",
        "EventType",
        "OccurredAtUtc",
        "PayloadJson",
        "TraceParent",
        "TraceState"
    ];

    private readonly Dictionary<string, SegmentGroup> _incomplete = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CompletedGroup> _completed = new(StringComparer.Ordinal);

    public LetterSubmittedEvent? Add(CesEventSegment segment)
    {
        if (_completed.TryGetValue(segment.LogicalId, out var completed))
        {
            return completed.AddReplaySegment(segment);
        }

        if (!_incomplete.TryGetValue(segment.LogicalId, out var group))
        {
            group = new SegmentGroup(segment);
            _incomplete.Add(segment.LogicalId, group);
        }

        group.Add(segment);
        if (!group.IsComplete)
        {
            return null;
        }

        var result = ParseApplicationEvent(group.GetData());
        _incomplete.Remove(segment.LogicalId);
        _completed.Add(segment.LogicalId, new CompletedGroup(group, result));
        return result;
    }

    public void ThrowIfIncomplete()
    {
        if (_incomplete.Count > 0)
        {
            throw new InvalidDataException("A CES logical message remained incomplete at the end of the read window.");
        }
    }

    public static CesEventSegment Parse(ReadOnlyMemory<byte> body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The CES CloudEvent envelope is not valid JSON.", exception);
        }

        using (document)
        {
            var root = document.RootElement;
            if (RequiredString(root, "specversion") != "1.0"
                || RequiredString(root, "type") != "com.microsoft.SQL.CES.DML.V1"
                || RequiredString(root, "source") != "/"
                || RequiredString(root, "operation") != "INS"
                || RequiredString(root, "datacontenttype") != "application/json")
            {
                throw new InvalidDataException("The CES CloudEvent source, operation, or schema is not supported.");
            }

            var segmentIndex = RequiredInt32(root, "segmentindex");
            if (segmentIndex < 0)
            {
                throw new InvalidDataException("The CES segment index is invalid.");
            }

            var logicalId = RequiredString(root, "logicalid");
            if (string.IsNullOrWhiteSpace(logicalId) || string.IsNullOrWhiteSpace(RequiredString(root, "id")))
            {
                throw new InvalidDataException("The CES CloudEvent identifiers are invalid.");
            }

            return new CesEventSegment(
                logicalId,
                segmentIndex,
                RequiredBoolean(root, "finalsegment"),
                RequiredString(root, "data"));
        }
    }

    private static LetterSubmittedEvent ParseApplicationEvent(string data)
    {
        JsonDocument cesData;
        try
        {
            cesData = JsonDocument.Parse(data);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The reassembled CES data attribute is not valid JSON.", exception);
        }

        using (cesData)
        {
            var eventSource = RequiredObject(cesData.RootElement, "eventsource");
            if (RequiredString(eventSource, "db") != "saas"
                || RequiredString(eventSource, "schema") != "dbo"
                || RequiredString(eventSource, "tbl") != "ChildrenIntegrationEvents")
            {
                throw new InvalidDataException("The CES event source is not the public Children integration-event table.");
            }

            var columns = RequiredArray(eventSource, "cols").EnumerateArray().ToArray();
            var columnNames = columns
                .Select(column =>
                {
                    _ = RequiredString(column, "type");
                    _ = RequiredInt32(column, "index");
                    return RequiredString(column, "name");
                })
                .ToHashSet(StringComparer.Ordinal);
            if (columns.Length != ExpectedColumns.Count || !columnNames.SetEquals(ExpectedColumns))
            {
                throw new InvalidDataException("The CES source table schema does not match the approved event contract.");
            }

            var currentRow = RequiredObject(cesData.RootElement, "eventrow");
            _ = RequiredString(currentRow, "old");
            var currentJson = RequiredString(currentRow, "current");
            JsonDocument row;
            try
            {
                row = JsonDocument.Parse(currentJson);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("The CES current-row data is not valid JSON.", exception);
            }

            using (row)
            {
                var rowRoot = row.RootElement;
                var eventId = RequiredGuid(rowRoot, "EventId");
                var letterId = RequiredGuid(rowRoot, "LetterId");
                var requestId = RequiredGuid(rowRoot, "RequestId");
                if (RequiredString(rowRoot, "EventType") != "children.letter-submitted.v1"
                    || !DateTimeOffset.TryParse(
                        RequiredString(rowRoot, "OccurredAtUtc"),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out var occurredAtUtc))
                {
                    throw new InvalidDataException("The CES row does not match the approved event schema.");
                }

                var payloadJson = RequiredString(rowRoot, "PayloadJson");
                ValidateApplicationPayload(payloadJson, eventId, letterId, requestId, occurredAtUtc);
                return new LetterSubmittedEvent(eventId, letterId, requestId, occurredAtUtc, payloadJson);
            }
        }
    }

    private static void ValidateApplicationPayload(
        string payloadJson,
        Guid expectedEventId,
        Guid expectedLetterId,
        Guid expectedRequestId,
        DateTimeOffset expectedOccurredAtUtc)
    {
        JsonDocument payload;
        try
        {
            payload = JsonDocument.Parse(payloadJson);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The application event payload is not valid JSON.", exception);
        }

        using (payload)
        {
            var root = payload.RootElement;
            if (RequiredGuid(root, "eventId") != expectedEventId
                || RequiredString(root, "type") != "children.letter-submitted.v1"
                || RequiredInt32(root, "schemaVersion") != 1
                || RequiredGuid(root, "letterId") != expectedLetterId
                || RequiredGuid(root, "requestId") != expectedRequestId
                || RequiredGuid(root, "correlationId") != expectedLetterId
                || RequiredGuid(root, "causationId") != expectedRequestId
                || !DateTimeOffset.TryParse(
                    RequiredString(root, "occurredAt"),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var occurredAtUtc)
                || occurredAtUtc != expectedOccurredAtUtc)
            {
                throw new InvalidDataException("The application event payload does not match the CES row.");
            }

            var data = RequiredObject(root, "data");
            _ = RequiredString(data, "childName");
            _ = RequiredString(data, "childEmail");
            _ = RequiredString(data, "originalText");
        }
    }

    private static JsonElement RequiredObject(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object
            ? value
            : throw new InvalidDataException($"The CES event is missing the '{name}' object.");

    private static JsonElement RequiredArray(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value
            : throw new InvalidDataException($"The CES event is missing the '{name}' array.");

    private static string RequiredString(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new InvalidDataException($"The CES event is missing the '{name}' string.");

    private static int RequiredInt32(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var result)
            ? result
            : throw new InvalidDataException($"The CES event is missing the '{name}' integer.");

    private static bool RequiredBoolean(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value)
        && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : throw new InvalidDataException($"The CES event is missing the '{name}' boolean.");

    private static Guid RequiredGuid(JsonElement parent, string name) =>
        Guid.TryParse(RequiredString(parent, name), out var value)
            ? value
            : throw new InvalidDataException($"The CES event contains an invalid '{name}' identifier.");

    private sealed class SegmentGroup
    {
        private readonly Dictionary<int, CesEventSegment> _segments = [];
        private int? _finalIndex;

        public SegmentGroup(CesEventSegment first) => Add(first);

        public bool IsComplete =>
            _finalIndex is { } finalIndex
            && _segments.Count == finalIndex + 1
            && Enumerable.Range(0, finalIndex + 1).All(_segments.ContainsKey);

        public void Add(CesEventSegment segment)
        {
            if (_segments.TryGetValue(segment.SegmentIndex, out var existing))
            {
                if (existing != segment)
                {
                    throw new InvalidDataException("A duplicate CES segment carried different content.");
                }

                return;
            }

            if (_finalIndex is { } finalIndex && segment.SegmentIndex > finalIndex)
            {
                throw new InvalidDataException("The CES segment sequence has conflicting final-segment metadata.");
            }

            if (_finalIndex is { } knownFinal
                && knownFinal == segment.SegmentIndex
                && !segment.FinalSegment)
            {
                throw new InvalidDataException("The CES final-segment marker is inconsistent.");
            }

            if (segment.FinalSegment && _finalIndex is { } otherFinal && otherFinal != segment.SegmentIndex)
            {
                throw new InvalidDataException("The CES segment sequence has conflicting final-segment metadata.");
            }

            if (segment.FinalSegment && _segments.Keys.Any(index => index > segment.SegmentIndex))
            {
                throw new InvalidDataException("A CES segment appeared after the declared final segment.");
            }

            if (segment.FinalSegment)
            {
                _finalIndex = segment.SegmentIndex;
            }

            if (_finalIndex is { } lastIndex && segment.SegmentIndex > lastIndex)
            {
                throw new InvalidDataException("A CES segment appeared after the declared final segment.");
            }

            _segments.Add(segment.SegmentIndex, segment);
        }

        public string GetData() =>
            string.Concat(Enumerable.Range(0, _finalIndex!.Value + 1).Select(index => _segments[index].Data));

        public bool Matches(CesEventSegment segment) =>
            _segments.TryGetValue(segment.SegmentIndex, out var existing) && existing == segment;

        public int SegmentCount => _segments.Count;
    }

    private sealed class CompletedGroup(SegmentGroup original, LetterSubmittedEvent result)
    {
        private readonly HashSet<int> _replaySegments = [];

        public LetterSubmittedEvent? AddReplaySegment(CesEventSegment segment)
        {
            if (!original.Matches(segment))
            {
                throw new InvalidDataException("A repeated CES logical message changed a segment.");
            }

            _replaySegments.Add(segment.SegmentIndex);
            if (_replaySegments.Count != original.SegmentCount)
            {
                return null;
            }

            _replaySegments.Clear();
            return result;
        }
    }
}

internal sealed record CesEventSegment(
    string LogicalId,
    int SegmentIndex,
    bool FinalSegment,
    string Data);
