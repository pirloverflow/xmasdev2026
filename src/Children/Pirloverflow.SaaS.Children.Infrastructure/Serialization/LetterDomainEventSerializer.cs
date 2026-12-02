using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Infrastructure.Serialization;

public sealed class LetterDomainEventSerializer
{
    public const string RegisteredEventType = "children.letter-registered.v1";
    public const int RegisteredSchemaVersion = 1;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    public SerializedLetterDomainEvent Serialize(LetterRegistered registered)
    {
        ArgumentNullException.ThrowIfNull(registered);
        Validate(registered);

        return new SerializedLetterDomainEvent(
            RegisteredEventType,
            RegisteredSchemaVersion,
            LetterRegistrationPayload.Serialize(registered));
    }

    public LetterRegistered Deserialize(
        string eventType,
        int schemaVersion,
        ReadOnlyMemory<byte> payloadUtf8)
    {
        if (!string.Equals(eventType, RegisteredEventType, StringComparison.Ordinal)
            || schemaVersion != RegisteredSchemaVersion)
        {
            throw new NotSupportedException("The domain event type or schema version is not supported.");
        }

        var json = StrictUtf8.GetString(payloadUtf8.Span);
        var payload = LetterRegistrationPayload.Deserialize(json)
            ?? throw new JsonException("The domain event payload is empty.");
        var letterId = Guid.Parse(payload.LetterId);
        var registered = new LetterRegistered(
            payload.RequestId,
            payload.ChildReference,
            new LetterId(letterId.ToString("D")),
            payload.SeasonYear,
            payload.ChildName,
            payload.ChildEmail,
            payload.OriginalText,
            payload.SubmittedAtUtc,
            payload.StreamVersion);
        Validate(registered);
        return registered;
    }

    private static void Validate(LetterRegistered registered)
    {
        _ = Letter.Rehydrate([registered]);
    }
}

public sealed record SerializedLetterDomainEvent(
    string EventType,
    int SchemaVersion,
    ReadOnlyMemory<byte> PayloadUtf8);
