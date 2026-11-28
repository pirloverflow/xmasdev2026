using System.Text;
using System.Text.Json;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

public sealed class CesChangeEventReassembler
{
    private readonly Dictionary<string, SegmentGroup> _incomplete = new(StringComparer.Ordinal);
    private readonly int _maximumIncompleteGroups;
    private readonly int _maximumBufferedBytes;
    private readonly TimeSpan _timeout;
    private readonly TimeProvider _timeProvider;
    private int _bufferedBytes;

    public CesChangeEventReassembler(
        int maximumIncompleteGroups = 128,
        int maximumBufferedBytes = 16 * 1024 * 1024,
        TimeSpan? timeout = null,
        TimeProvider? timeProvider = null)
    {
        if (maximumIncompleteGroups <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumIncompleteGroups));
        }

        if (maximumBufferedBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBufferedBytes));
        }

        _maximumIncompleteGroups = maximumIncompleteGroups;
        _maximumBufferedBytes = maximumBufferedBytes;
        _timeout = timeout ?? TimeSpan.FromSeconds(120);
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public CesReassembledMessage? Add(CesEventSegment segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ValidateSegment(segment);
        ThrowIfExpired();

        var isNewGroup = !_incomplete.TryGetValue(segment.LogicalId, out var group);
        if (isNewGroup)
        {
            if (_incomplete.Count >= _maximumIncompleteGroups)
            {
                throw new InvalidDataException("CES incomplete-group capacity was exceeded.");
            }
        }

        group ??= new SegmentGroup(_timeProvider.GetUtcNow());
        var additionalBytes = group.GetAdditionalBytes(segment);
        if (additionalBytes > _maximumBufferedBytes - _bufferedBytes)
        {
            throw new InvalidDataException("CES reassembly buffer capacity was exceeded.");
        }

        if (isNewGroup)
        {
            _incomplete.Add(segment.LogicalId, group);
        }

        group.AddValidated(segment);
        _bufferedBytes += additionalBytes;
        if (!group.IsComplete)
        {
            return null;
        }

        _incomplete.Remove(segment.LogicalId);
        _bufferedBytes -= group.BufferedBytes;
        return new CesReassembledMessage(
            segment.LogicalId,
            group.GetData(),
            group.SequenceNumbers.Order().ToArray());
    }

    public void ThrowIfExpired()
    {
        var now = _timeProvider.GetUtcNow();
        if (_incomplete.Values.Any(group => now - group.CreatedAt >= _timeout))
        {
            throw new InvalidDataException("A CES logical message exceeded the reassembly timeout.");
        }
    }

    public void ThrowIfIncomplete()
    {
        if (_incomplete.Count > 0)
        {
            throw new InvalidDataException("A CES logical message remained incomplete at the end of the read window.");
        }
    }

    public static CesEventSegment Parse(ReadOnlyMemory<byte> body, long sequenceNumber)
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

            var logicalId = RequiredString(root, "logicalid");
            var envelopeId = RequiredString(root, "id");
            var segmentIndex = RequiredInt32(root, "segmentindex");
            if (string.IsNullOrWhiteSpace(logicalId)
                || string.IsNullOrWhiteSpace(envelopeId)
                || segmentIndex < 0
                || sequenceNumber < 0)
            {
                throw new InvalidDataException("The CES CloudEvent identifiers or segment index are invalid.");
            }

            return new CesEventSegment(
                logicalId,
                envelopeId,
                segmentIndex,
                RequiredBoolean(root, "finalsegment"),
                RequiredString(root, "data"),
                RequiredString(root, "source"),
                RequiredString(root, "type"),
                RequiredString(root, "operation"),
                sequenceNumber);
        }
    }

    private static void ValidateSegment(CesEventSegment segment)
    {
        if (string.IsNullOrWhiteSpace(segment.LogicalId)
            || string.IsNullOrWhiteSpace(segment.EnvelopeId)
            || segment.SegmentIndex < 0
            || segment.SequenceNumber < 0
            || segment.Source != "/"
            || segment.EventType != "com.microsoft.SQL.CES.DML.V1"
            || segment.Operation != "INS")
        {
            throw new InvalidDataException("The CES segment identity or source is unsupported.");
        }
    }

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

    private sealed class SegmentGroup
    {
        private readonly Dictionary<int, CesEventSegment> _segments = [];
        private int? _finalIndex;

        public SegmentGroup(DateTimeOffset createdAt) => CreatedAt = createdAt;

        public DateTimeOffset CreatedAt { get; }

        public int BufferedBytes { get; private set; }

        public HashSet<long> SequenceNumbers { get; } = [];

        public bool IsComplete =>
            _finalIndex is { } finalIndex
            && _segments.Count == finalIndex + 1
            && Enumerable.Range(0, finalIndex + 1).All(_segments.ContainsKey);

        public int GetAdditionalBytes(CesEventSegment segment)
        {
            if (!string.Equals(segment.LogicalId, _segments.Values.FirstOrDefault()?.LogicalId ?? segment.LogicalId, StringComparison.Ordinal)
                || _segments.Values.Any(existing =>
                    existing.Source != segment.Source
                    || existing.EventType != segment.EventType
                    || existing.Operation != segment.Operation))
            {
                throw new InvalidDataException("CES segments in a logical message have conflicting identities.");
            }

            if (_segments.TryGetValue(segment.SegmentIndex, out var existing))
            {
                if (!SameContent(existing, segment))
                {
                    throw new InvalidDataException("A duplicate CES segment carried different content.");
                }

                return Encoding.UTF8.GetByteCount(segment.Data);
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

            return Encoding.UTF8.GetByteCount(segment.Data);
        }

        public void AddValidated(CesEventSegment segment)
        {
            if (_segments.ContainsKey(segment.SegmentIndex))
            {
                SequenceNumbers.Add(segment.SequenceNumber);
                BufferedBytes += Encoding.UTF8.GetByteCount(segment.Data);
                return;
            }

            if (segment.FinalSegment)
            {
                _finalIndex = segment.SegmentIndex;
            }

            _segments.Add(segment.SegmentIndex, segment);
            SequenceNumbers.Add(segment.SequenceNumber);
            var bytes = Encoding.UTF8.GetByteCount(segment.Data);
            BufferedBytes += bytes;
        }

        public string GetData() =>
            string.Concat(Enumerable.Range(0, _finalIndex!.Value + 1).Select(index => _segments[index].Data));

        private static bool SameContent(CesEventSegment left, CesEventSegment right) =>
            left.LogicalId == right.LogicalId
            && left.SegmentIndex == right.SegmentIndex
            && left.FinalSegment == right.FinalSegment
            && left.Data == right.Data
            && left.Source == right.Source
            && left.EventType == right.EventType
            && left.Operation == right.Operation;
    }
}

public sealed record CesEventSegment(
    string LogicalId,
    string EnvelopeId,
    int SegmentIndex,
    bool FinalSegment,
    string Data,
    string Source,
    string EventType,
    string Operation,
    long SequenceNumber);

public sealed record CesReassembledMessage(
    string LogicalId,
    string Data,
    IReadOnlyList<long> SequenceNumbers);
