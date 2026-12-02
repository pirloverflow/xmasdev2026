using System.Text.Json;
using System.Text.Json.Serialization;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed record LetterRegistrationPayload(
    Guid RequestId,
    Guid ChildReference,
    string LetterId,
    int SeasonYear,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    DateTimeOffset SubmittedAtUtc,
    int StreamVersion)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static byte[] Serialize(LetterRegistered registered)
    {
        ArgumentNullException.ThrowIfNull(registered);
        return JsonSerializer.SerializeToUtf8Bytes(
            new LetterRegistrationPayload(
                registered.RequestId,
                registered.ChildReference,
                registered.LetterId.Value,
                registered.SeasonYear,
                registered.ChildName,
                registered.ChildEmail,
                registered.OriginalText,
                registered.SubmittedAtUtc,
                registered.StreamVersion),
            JsonOptions);
    }

    public static LetterRegistrationPayload? Deserialize(string json) =>
        JsonSerializer.Deserialize<LetterRegistrationPayload>(json, JsonOptions);
}
