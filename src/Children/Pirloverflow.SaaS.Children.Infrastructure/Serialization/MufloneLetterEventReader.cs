using System.Text;
using Microsoft.EntityFrameworkCore;
using Muflone.Core;
using Muflone.Persistence.Sql.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure;

namespace Pirloverflow.SaaS.Children.Infrastructure.Serialization;

public sealed class MufloneLetterEventReader(IDbContextFactory<ChildrenDbContext> contextFactory)
{
    public const string PayloadFormat = "MufloneJsonV1";
    public const int SchemaVersion = 1;
    private const string AggregateName = "letter";

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        MissingMemberHandling = MissingMemberHandling.Error,
        TypeNameHandling = TypeNameHandling.None,
        Converters = [new DomainIdJsonConverter()]
    };

    public async Task<Letter?> ReadAsync(
        IDomainId id,
        long? requestedVersion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (requestedVersion is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requestedVersion));
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var records = await context.Set<EventStore>()
            .AsNoTracking()
            .Where(record => record.AggregateName == AggregateName && record.AggregateId == id.Value)
            .OrderBy(record => record.Version)
            .ToArrayAsync(cancellationToken);

        if (records.Length == 0)
        {
            return null;
        }

        var supportedRecords = records
            .Where(record => requestedVersion is null || record.Version <= requestedVersion.Value)
            .ToArray();
        if (supportedRecords.Length == 0
            || requestedVersion is { } version && supportedRecords[^1].Version != version)
        {
            throw new InvalidDataException("The requested letter stream version is not available.");
        }

        var events = new List<LetterRegistered>(supportedRecords.Length);
        for (var index = 0; index < supportedRecords.Length; index++)
        {
            var registered = Deserialize(supportedRecords[index]);
            if (registered.StreamVersion != index + 1)
            {
                throw new InvalidDataException("The letter event stream contains a version gap.");
            }

            events.Add(registered);
        }

        return Letter.Rehydrate(events.Cast<object>());
    }

    public async Task<LetterRegistered?> FindByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            throw new ArgumentException("A non-empty request identifier is required.", nameof(requestId));
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var record = await context.Set<EventStore>()
            .AsNoTracking()
            .Where(item => item.AggregateName == AggregateName
                && item.Version == 1
                && EF.Property<Guid?>(item, "RegistrationRequestId") == requestId)
            .SingleOrDefaultAsync(cancellationToken);
        return record is null ? null : Deserialize(record);
    }

    public async Task<long> GetHighWaterMarkAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Set<EventStore>()
            .AsNoTracking()
            .Where(record => record.AggregateName == AggregateName && record.Version == 1)
            .Select(record => (long?)record.CommitPosition)
            .MaxAsync(cancellationToken) ?? 0;
    }

    public async Task<IReadOnlyList<UnhandedLetterRegistration>> ReadUnhandedRegistrationsAsync(
        long afterPosition,
        long highWaterMark,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (afterPosition < 0 || highWaterMark < afterPosition)
        {
            throw new ArgumentOutOfRangeException(nameof(afterPosition));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var records = await context.Set<EventStore>()
            .AsNoTracking()
            .Where(record => record.AggregateName == AggregateName
                && record.Version == 1
                && record.CommitPosition > afterPosition
                && record.CommitPosition <= highWaterMark
                && !context.LetterAnalysisJobs.Any(job =>
                    job.DomainEventId == EF.Property<Guid?>(record, "DomainEventId")))
            .OrderBy(record => record.CommitPosition)
            .Take(batchSize)
            .ToArrayAsync(cancellationToken);
        return records
            .Select(record => new UnhandedLetterRegistration(Deserialize(record), record.CommitPosition))
            .ToArray();
    }

    private static LetterRegistered Deserialize(EventStore record)
    {
        if (record.AggregateName != AggregateName
            || !IsAllowedType(record.AggregateType, typeof(Letter))
            || !IsAllowedType(record.EventType, typeof(LetterRegistered)))
        {
            throw new NotSupportedException("The event store row is not a supported letter registration.");
        }

        var metadata = JObject.Parse(StrictUtf8.GetString(record.Metadata));
        if (!TryReadGuid(metadata, "CommitId", out var commitId)
            || !TryReadGuid(metadata, "DomainEventId", out var domainEventId)
            || !string.Equals((string?)metadata["PayloadFormat"], PayloadFormat, StringComparison.Ordinal)
            || (int?)metadata["SchemaVersion"] != SchemaVersion
            || !IsAllowedType((string?)metadata["AggregateClrTypeName"], typeof(Letter))
            || !IsAllowedType((string?)metadata["EventClrTypeName"], typeof(LetterRegistered)))
        {
            throw new InvalidDataException("The event store metadata is missing or unsupported.");
        }

        var payloadJson = StrictUtf8.GetString(record.Data);
        var payload = JObject.Parse(payloadJson);
        var registered = payload.ToObject<LetterRegistered>(JsonSerializer.Create(JsonSettings))
            ?? throw new InvalidDataException("The letter event payload is empty.");
        var traceParent = (string?)metadata["TraceParent"];
        var traceState = (string?)metadata["TraceState"];
        if (traceParent is not null)
        {
            if (!System.Diagnostics.ActivityContext.TryParse(traceParent, traceState, isRemote: true, out _))
            {
                throw new InvalidDataException("The event store trace metadata is invalid.");
            }

            registered.Headers.Customs["TraceParent"] = traceParent;
            if (traceState is not null)
            {
                registered.Headers.Customs["TraceState"] = traceState;
            }
        }
        else if (traceState is not null)
        {
            throw new InvalidDataException("TraceState cannot be present without TraceParent.");
        }

        if (registered.MessageId != domainEventId
            || registered.RequestId != commitId
            || registered.Headers.CorrelationId != commitId
            || registered.Version != record.Version
            || registered.StreamVersion != record.Version
            || registered.LetterId.Value != record.AggregateId
            || registered.AggregateId.Value != record.AggregateId)
        {
            throw new InvalidDataException("The letter event payload does not match its store metadata.");
        }

        _ = Letter.Rehydrate([registered]);
        return registered;
    }

    private static bool IsAllowedType(string? typeName, Type supportedType) =>
        string.Equals(typeName, supportedType.Name, StringComparison.Ordinal)
        || string.Equals(typeName, supportedType.FullName, StringComparison.Ordinal)
        || string.Equals(typeName, supportedType.AssemblyQualifiedName, StringComparison.Ordinal);

    private static bool TryReadGuid(JObject metadata, string propertyName, out Guid value)
    {
        var token = metadata[propertyName];
        if (token?.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out value))
        {
            return value != Guid.Empty;
        }

        value = Guid.Empty;
        return false;
    }

    private sealed class DomainIdJsonConverter : JsonConverter<IDomainId>
    {
        public override IDomainId? ReadJson(
            JsonReader reader,
            Type objectType,
            IDomainId? existingValue,
            bool hasExistingValue,
            JsonSerializer serializer)
        {
            var token = JToken.Load(reader);
            var value = token.Type == JTokenType.String
                ? token.Value<string>()
                : (string?)token["Value"];
            if (value is null
                || !Guid.TryParse(value, out var id)
                || id == Guid.Empty)
            {
                throw new JsonSerializationException("The letter aggregate identifier is invalid.");
            }

            return new LetterId(id.ToString("D"));
        }

        public override void WriteJson(JsonWriter writer, IDomainId? value, JsonSerializer serializer) =>
            writer.WriteValue(value?.Value);
    }
}

public sealed record UnhandedLetterRegistration(LetterRegistered Event, long CommitPosition);
