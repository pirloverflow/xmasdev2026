using System.Security.Cryptography;
using System.Text.Json;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

public static class ChildrenReceiptHashes
{
    private const string ChildrenSource = "urn:pirloverflow:saas:children";

    public static string ComputeRegistrationHash(ChildrenRegistrationV3 registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        var normalized = registration with
        {
            Wishes = registration.Wishes.OrderBy(wish => wish.Ordinal).ToArray()
        };
        return Hash(JsonSerializer.SerializeToUtf8Bytes(normalized));
    }

    public static string ComputeMuflonePayloadHash(
        Guid eventId,
        DateTimeOffset occurredAtUtc,
        ChildrenRegistrationV3 registration)
    {
        var normalized = registration with
        {
            Wishes = registration.Wishes.OrderBy(wish => wish.Ordinal).ToArray()
        };
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            source = ChildrenSource,
            type = ChildrenLetterSubmittedV3.EventType,
            id = eventId,
            time = occurredAtUtc,
            data = normalized
        });
        return Hash(canonical);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
