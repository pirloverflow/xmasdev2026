using System.Diagnostics;
using System.Globalization;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

public sealed class ChildrenCloudEventReader
{
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 32
    };

    public ParsedChildrenLetter Read(ReadOnlyMemory<byte> utf8Json)
    {
        try
        {
            using var document = JsonDocument.Parse(utf8Json, DocumentOptions);
            RejectDuplicateProperties(document.RootElement);
            var root = document.RootElement;
            RequireString(root, "specversion", "1.0");
            var eventId = RequireGuid(root, "id");
            RequireString(root, "source", ChildrenLetterSubmittedV2.Source);
            var eventType = RequireNonblank(root, "type");
            var isLegacySchema = eventType == ChildrenLetterSubmittedV2.EventType;
            if (!isLegacySchema && eventType != ChildrenLetterSubmittedV3.EventType)
            {
                throw Invalid("invalid_cloud_event");
            }

            var registration = root.GetProperty("data");
            EnsureOnlyProperties(
                root,
                ["specversion", "id", "source", "type", "subject", "time", "datacontenttype",
                    "correlationid", "causationid", "traceparent", "tracestate", "data"]);
            EnsureOnlyProperties(
                registration,
                isLegacySchema
                    ? ["letterId", "requestId", "childReference", "seasonYear", "childName", "childEmail",
                        "originalText", "wishes"]
                    : ["letterId", "requestId", "childReference", "childName", "childEmail", "originalText", "wishes"]);
            var letterId = RequireGuid(registration, "letterId");
            var requestId = RequireGuid(registration, "requestId");
            var childReference = RequireGuid(registration, "childReference");
            RequireGuid(root, "correlationid", letterId);
            RequireGuid(root, "causationid", requestId);
            RequireString(root, "subject", $"letters/{letterId:D}");
            RequireString(root, "datacontenttype", "application/json");
            var occurredAtUtc = RequireUtc(root, "time");
            var traceParent = OptionalString(root, "traceparent");
            var traceState = OptionalString(root, "tracestate");
            if ((traceState is not null && traceParent is null)
                || (traceParent is not null
                    && (!IsCanonicalTraceParent(traceParent)
                        || !ActivityContext.TryParse(traceParent, traceState, out _))))
            {
                throw Invalid("invalid_trace_context");
            }

            if (isLegacySchema)
            {
                var legacySeasonYear = RequireInt32(registration, "seasonYear");
                if (legacySeasonYear is < 1 or > 9999)
                {
                    throw Invalid("invalid_registration");
                }
            }

            var childName = RequireNonblank(registration, "childName");
            var childEmail = RequireNonblank(registration, "childEmail");
            if (!new EmailAddressAttribute().IsValid(childEmail))
            {
                throw Invalid("invalid_registration");
            }
            var originalText = RequireNonblank(registration, "originalText");
            var wishesElement = registration.GetProperty("wishes");
            if (wishesElement.ValueKind != JsonValueKind.Array || wishesElement.GetArrayLength() == 0)
            {
                throw Invalid("invalid_registration");
            }

            var wishes = wishesElement.EnumerateArray().Select(wish =>
                {
                    EnsureOnlyProperties(wish, ["wishId", "ordinal", "originalText", "originalQuantityText"]);
                    return new RegisteredWishV2(
                        RequireGuid(wish, "wishId"),
                        RequireInt32(wish, "ordinal"),
                        RequireNonblank(wish, "originalText"),
                        RequireNullableString(wish, "originalQuantityText"));
                })
                .OrderBy(wish => wish.Ordinal)
                .ToArray();
            if (wishes.Select(wish => wish.WishId).Distinct().Count() != wishes.Length
                || wishes.Select(wish => wish.Ordinal).Where((ordinal, index) => ordinal != index + 1).Any())
            {
                throw Invalid("invalid_registration");
            }

            var data = new ChildrenRegistrationV3(
                letterId,
                requestId,
                childReference,
                childName,
                childEmail,
                originalText,
                wishes);
            var canonicalBytes = JsonSerializer.SerializeToUtf8Bytes(new
            {
                specversion = "1.0",
                id = eventId,
                source = ChildrenLetterSubmittedV2.Source,
                type = eventType,
                subject = $"letters/{letterId:D}",
                time = occurredAtUtc,
                datacontenttype = "application/json",
                correlationid = letterId,
                causationid = requestId,
                traceparent = traceParent,
                tracestate = traceState,
                data
            });
            var canonicalHash = ChildrenReceiptHashes.ComputeRegistrationHash(data);
            var payloadHash = Convert.ToHexString(SHA256.HashData(canonicalBytes));
            return new ParsedChildrenLetter(
                eventId,
                occurredAtUtc,
                data,
                traceParent,
                traceState,
                canonicalHash,
                payloadHash,
                isLegacySchema ? 2 : 3,
                eventType);
        }
        catch (ChildrenCloudEventException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException
            or FormatException or OverflowException)
        {
            throw new ChildrenCloudEventException("invalid_cloud_event", exception);
        }
    }

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw Invalid("duplicate_json_property");
                }

                RejectDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                RejectDuplicateProperties(item);
            }
        }
    }

    private static string RequireString(JsonElement parent, string propertyName, string expected)
    {
        var value = parent.GetProperty(propertyName).GetString();
        if (!string.Equals(value, expected, StringComparison.Ordinal))
        {
            throw Invalid("invalid_cloud_event");
        }

        return value!;
    }

    private static Guid RequireGuid(JsonElement parent, string propertyName, Guid? expected = null)
    {
        if (!Guid.TryParse(parent.GetProperty(propertyName).GetString(), out var value)
            || value == Guid.Empty
            || (expected.HasValue && value != expected.Value))
        {
            throw Invalid("invalid_registration");
        }

        return value;
    }

    private static int RequireInt32(JsonElement parent, string propertyName)
    {
        var value = parent.GetProperty(propertyName).GetInt32();
        if (value <= 0)
        {
            throw Invalid("invalid_registration");
        }

        return value;
    }

    private static string RequireNonblank(JsonElement parent, string propertyName)
    {
        var value = parent.GetProperty(propertyName).GetString();
        return string.IsNullOrWhiteSpace(value) ? throw Invalid("invalid_registration") : value;
    }

    private static void EnsureOnlyProperties(JsonElement element, string[] allowed)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name))
            {
                throw Invalid("unsupported_json_property");
            }
        }
    }

    private static string? OptionalString(JsonElement parent, string propertyName) =>
        parent.TryGetProperty(propertyName, out var value) ? value.GetString() : null;

    private static string? RequireNullableString(JsonElement parent, string propertyName)
    {
        var value = parent.GetProperty(propertyName);
        return value.ValueKind == JsonValueKind.Null ? null : value.GetString();
    }

    private static bool IsCanonicalTraceParent(string traceParent)
    {
        if (traceParent.Length != 55 || traceParent[2] != '-' || traceParent[35] != '-' || traceParent[52] != '-')
        {
            return false;
        }

        for (var index = 0; index < traceParent.Length; index++)
        {
            if (index is 2 or 35 or 52)
            {
                continue;
            }

            if (traceParent[index] is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return !traceParent.AsSpan(0, 2).SequenceEqual("ff");
    }

    private static DateTimeOffset RequireUtc(JsonElement parent, string propertyName)
    {
        var text = parent.GetProperty(propertyName).GetString();
        if (text is null
            || !DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var value)
            || value.Offset != TimeSpan.Zero
            || !(text.EndsWith('Z') || text.EndsWith("+00:00", StringComparison.Ordinal)))
        {
            throw Invalid("invalid_event_time");
        }

        return value;
    }

    private static ChildrenCloudEventException Invalid(string code) => new(code);
}

public sealed record ParsedChildrenLetter(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    ChildrenRegistrationV3 Registration,
    string? TraceParent,
    string? TraceState,
    string RegistrationHash,
    string PayloadHash,
    int RegistrationVersion,
    string EventType);

public sealed class ChildrenCloudEventException(string safeErrorCode, Exception? innerException = null)
    : Exception(safeErrorCode, innerException)
{
    public string SafeErrorCode { get; } = safeErrorCode;
}
