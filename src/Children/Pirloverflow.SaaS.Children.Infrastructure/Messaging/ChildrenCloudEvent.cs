using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public static class ChildrenCloudEvent
{
    public static byte[] Serialize(LetterRegistered fact, IReadOnlyList<AnalyzedWish> wishes)
    {
        var data = CreateRegistration(fact, wishes);
        var letterId = data.LetterId;
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            specversion = "1.0",
            id = fact.MessageId,
            source = ChildrenLetterSubmittedV3.Source,
            type = ChildrenLetterSubmittedV3.EventType,
            subject = $"letters/{letterId:D}",
            time = fact.SubmittedAtUtc,
            datacontenttype = "application/json",
            correlationid = letterId,
            causationid = fact.RequestId,
            data
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    public static ChildrenRegistrationV3 CreateRegistration(LetterRegistered fact, IReadOnlyList<AnalyzedWish> wishes)
    {
        // ArgumentNullException.ThrowIfNull(fact);
        // ArgumentNullException.ThrowIfNull(wishes);
        // if (wishes.Count == 0 || !WishEvidenceValidator.IsValid(fact.OriginalText, wishes))
        // {
        //     throw new InvalidWishEvidenceException();
        // }

        return new ChildrenRegistrationV3(
            Guid.Parse(fact.LetterId.Value), fact.RequestId, fact.ChildReference, fact.ChildName, fact.ChildEmail,
            fact.OriginalText, wishes.Select((wish, index) => new RegisteredWishV2(
                CreateVersionFiveId(fact.MessageId, (index + 1).ToString(CultureInfo.InvariantCulture)),
                index + 1, wish.OriginalText, wish.OriginalQuantityText)).ToArray());
    }

    public static Guid CreateVersionFiveId(Guid namespaceId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var nameBytes = Encoding.UTF8.GetBytes(name);
        var input = new byte[16 + nameBytes.Length];
        namespaceId.TryWriteBytes(input.AsSpan(0, 16), bigEndian: true, out _);
        nameBytes.CopyTo(input, 16);
        var hash = SHA1.HashData(input);
        hash[6] = (byte)((hash[6] & 0x0f) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3f) | 0x80);
        return new Guid(hash.AsSpan(0, 16), bigEndian: true);
    }
}
