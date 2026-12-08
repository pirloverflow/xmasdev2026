using Muflone.Core;
using Muflone.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.Children.MufloneIntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

public sealed class ChildrenMufloneEventSerializer : ISerializer
{
    private static readonly JsonSerializerSettings Settings = new()
    {
        TypeNameHandling = TypeNameHandling.None,
        MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
        MaxDepth = 32,
        Converters = [new ChildrenLetterIntegrationIdConverter()]
    };

    public Task<T?> DeserializeAsync<T>(
        string serializedData,
        CancellationToken cancellationToken = default)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return Task.FromResult(JsonConvert.DeserializeObject<T>(serializedData, Settings));
        }
        catch (Exception exception) when (
            exception is JsonException or ArgumentException or FormatException or OverflowException or NullReferenceException)
        {
            throw new InvalidDataException("invalid_muflone_payload");
        }
    }

    public Task<string> SerializeAsync<T>(T data, CancellationToken cancellationToken = default)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(JsonConvert.SerializeObject(data, Settings));
    }

    private sealed class ChildrenLetterIntegrationIdConverter : JsonConverter<IDomainId>
    {
        public override IDomainId? ReadJson(
            JsonReader reader,
            Type objectType,
            IDomainId? existingValue,
            bool hasExistingValue,
            JsonSerializer serializer)
        {
            if (reader.TokenType != JsonToken.StartObject)
            {
                throw new JsonSerializationException("invalid_muflone_domain_id");
            }

            var valueToken = JObject.Load(reader).GetValue("Value", StringComparison.Ordinal);
            if (valueToken?.Type != JTokenType.String
                || !Guid.TryParse(valueToken.Value<string>(), out var value)
                || value == Guid.Empty)
            {
                throw new JsonSerializationException("invalid_muflone_domain_id");
            }

            return new ChildrenLetterIntegrationId(value.ToString("D"));
        }

        public override void WriteJson(JsonWriter writer, IDomainId? value, JsonSerializer serializer)
        {
            writer.WriteStartObject();
            writer.WritePropertyName("Value");
            writer.WriteValue(value?.Value);
            writer.WriteEndObject();
        }
    }
}
