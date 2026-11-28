using System.Globalization;
using System.Text;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

public sealed class CesApplicationEventReader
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

    private readonly string _sourceDatabaseName;

    public CesApplicationEventReader(string sourceDatabaseName)
    {
        if (string.IsNullOrWhiteSpace(sourceDatabaseName))
        {
            throw new ArgumentException("The CES source database name is required.", nameof(sourceDatabaseName));
        }

        _sourceDatabaseName = sourceDatabaseName;
    }

    public CesApplicationEvent Read(CesReassembledMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        using var cesData = ParseJson(message.Data, "The reassembled CES data attribute is not valid JSON.");
        var root = cesData.RootElement;
        var eventSource = RequiredObject(root, "eventsource");
        if (RequiredString(eventSource, "db") != _sourceDatabaseName
            || RequiredString(eventSource, "schema") != "dbo"
            || RequiredString(eventSource, "tbl") != "ChildrenIntegrationEvents")
        {
            throw new InvalidDataException("The CES event source is not the configured public Children integration-event table.");
        }

        ValidateColumns(RequiredArray(eventSource, "cols"));
        var eventRow = RequiredObject(root, "eventrow");
        _ = RequiredString(eventRow, "old");
        using var row = ParseJson(
            RequiredString(eventRow, "current"),
            "The CES current-row data is not valid JSON.");
        var rowRoot = row.RootElement;
        if (!HasExactlyProperties(
                rowRoot,
                "EventId",
                "LetterId",
                "RequestId",
                "EventType",
                "OccurredAtUtc",
                "PayloadJson",
                "TraceParent",
                "TraceState"))
        {
            throw new InvalidDataException("The CES current-row schema contains missing or unexpected columns.");
        }

        var eventId = RequiredGuid(rowRoot, "EventId");
        var letterId = RequiredGuid(rowRoot, "LetterId");
        var requestId = RequiredGuid(rowRoot, "RequestId");
        if (eventId == Guid.Empty
            || letterId == Guid.Empty
            || requestId == Guid.Empty
            || RequiredString(rowRoot, "EventType") != "children.letter-submitted.v2"
            || !DateTimeOffset.TryParse(
                RequiredString(rowRoot, "OccurredAtUtc"),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var occurredAtUtc)
            || occurredAtUtc.Offset != TimeSpan.Zero)
        {
            throw new InvalidDataException("The CES row does not match the approved V2 event schema.");
        }

        var payloadJson = RequiredString(rowRoot, "PayloadJson");
        var record = new IntegrationEventRecord
        {
            EventId = eventId,
            LetterId = letterId,
            RequestId = requestId,
            EventType = "children.letter-submitted.v2",
            OccurredAtUtc = occurredAtUtc,
            PayloadJson = payloadJson,
            TraceParent = OptionalString(rowRoot, "TraceParent"),
            TraceState = OptionalString(rowRoot, "TraceState")
        };
        if (!ChildrenEventPayloadValidator.IsValid(record))
        {
            throw new InvalidDataException("The application V2 event does not match its CES row.");
        }

        return new CesApplicationEvent(
            record.EventId,
            record.LetterId,
            record.RequestId,
            record.OccurredAtUtc,
            record.TraceParent,
            record.TraceState,
            Encoding.UTF8.GetBytes(record.PayloadJson));
    }

    private static void ValidateColumns(JsonElement columnsElement)
    {
        var columns = columnsElement.EnumerateArray().ToArray();
        var names = columns
            .Select(column =>
            {
                _ = RequiredString(column, "type");
                _ = RequiredInt32(column, "index");
                return RequiredString(column, "name");
            })
            .ToHashSet(StringComparer.Ordinal);
        if (columns.Length != ExpectedColumns.Count || !names.SetEquals(ExpectedColumns))
        {
            throw new InvalidDataException("The CES source table schema does not match the approved event contract.");
        }
    }

    private static JsonDocument ParseJson(string json, string errorMessage)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(errorMessage, exception);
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

    private static string? OptionalString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : throw new InvalidDataException($"The CES event contains an invalid '{name}' value.");
    }

    private static int RequiredInt32(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var result)
            ? result
            : throw new InvalidDataException($"The CES event is missing the '{name}' integer.");

    private static Guid RequiredGuid(JsonElement parent, string name) =>
        Guid.TryParse(RequiredString(parent, name), out var value)
            ? value
            : throw new InvalidDataException($"The CES event contains an invalid '{name}' identifier.");

    private static bool HasExactlyProperties(JsonElement element, params string[] expectedProperties)
    {
        var names = element.EnumerateObject().Select(property => property.Name).ToHashSet(StringComparer.Ordinal);
        return names.Count == expectedProperties.Length
            && names.SetEquals(expectedProperties);
    }
}

public sealed record CesApplicationEvent(
    Guid EventId,
    Guid LetterId,
    Guid RequestId,
    DateTimeOffset OccurredAtUtc,
    string? TraceParent,
    string? TraceState,
    byte[] PayloadUtf8);
