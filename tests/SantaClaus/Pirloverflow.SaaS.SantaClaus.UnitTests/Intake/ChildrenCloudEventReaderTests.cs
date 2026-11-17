using System.Text;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

namespace Pirloverflow.SaaS.SantaClaus.UnitTests.Intake;

public sealed class ChildrenCloudEventReaderTests
{
    private const string LetterId = "00000000-0000-4000-8000-000000000101";
    private const string RequestId = "00000000-0000-4000-8000-000000000401";
    private const string Payload = """
        {
          "specversion":"1.0",
          "id":"00000000-0000-4000-8000-000000000001",
          "source":"urn:pirloverflow:saas:children",
          "type":"children.letter-submitted.v2",
          "subject":"letters/LETTER_ID",
          "time":"2026-11-17T10:00:00Z",
          "datacontenttype":"application/json",
          "correlationid":"LETTER_ID",
          "causationid":"REQUEST_ID",
          "data":{
            "letterId":"LETTER_ID",
            "requestId":"REQUEST_ID",
            "childReference":"00000000-0000-4000-8000-000000000301",
            "seasonYear":2026,
            "childName":"Synthetic",
            "childEmail":"child@example.invalid",
            "originalText":"A train",
            "wishes":[
              {"wishId":"00000000-0000-4000-8000-000000000201","ordinal":1,"originalText":"train","originalQuantityText":"two, maybe"}
            ]
          }
        }
        """;

    [Fact]
    public void Reader_preserves_invalid_explicit_quantity_text_and_computes_stable_hash()
    {
        var source = Payload
            .Replace("LETTER_ID", LetterId, StringComparison.Ordinal)
            .Replace("REQUEST_ID", RequestId, StringComparison.Ordinal);
        var parsed = new ChildrenCloudEventReader().Read(Encoding.UTF8.GetBytes(source));

        Assert.Equal("two, maybe", parsed.Registration.Wishes.Single().OriginalQuantityText);
        Assert.Equal(1, parsed.Registration.Wishes.Single().Ordinal);
        Assert.Equal(64, parsed.RegistrationHash.Length);
    }

    [Fact]
    public void Reader_rejects_duplicate_critical_json_properties()
    {
        var source = Payload
            .Replace("LETTER_ID", LetterId, StringComparison.Ordinal)
            .Replace("REQUEST_ID", RequestId, StringComparison.Ordinal)
            .Replace("\"id\":\"00000000-0000-4000-8000-000000000001\",",
                "\"id\":\"00000000-0000-4000-8000-000000000001\",\"id\":\"00000000-0000-4000-8000-000000000002\",",
                StringComparison.Ordinal);

        var exception = Assert.Throws<ChildrenCloudEventException>(
            () => new ChildrenCloudEventReader().Read(Encoding.UTF8.GetBytes(source)));
        Assert.Equal("duplicate_json_property", exception.SafeErrorCode);
    }

    [Fact]
    public void Reader_rejects_cross_field_identity_mismatch()
    {
        var source = Payload
            .Replace("LETTER_ID", LetterId, StringComparison.Ordinal)
            .Replace("REQUEST_ID", RequestId, StringComparison.Ordinal)
            .Replace($"\"correlationid\":\"{LetterId}\"",
                "\"correlationid\":\"00000000-0000-4000-8000-000000000999\"",
                StringComparison.Ordinal);

        Assert.Throws<ChildrenCloudEventException>(
            () => new ChildrenCloudEventReader().Read(Encoding.UTF8.GetBytes(source)));
    }

    [Fact]
    public void Registration_hash_changes_when_original_quantity_changes()
    {
        var source = Payload
            .Replace("LETTER_ID", LetterId, StringComparison.Ordinal)
            .Replace("REQUEST_ID", RequestId, StringComparison.Ordinal);
        var changed = source.Replace("two, maybe", "three", StringComparison.Ordinal);
        var reader = new ChildrenCloudEventReader();

        Assert.NotEqual(
            reader.Read(Encoding.UTF8.GetBytes(source)).RegistrationHash,
            reader.Read(Encoding.UTF8.GetBytes(changed)).RegistrationHash);
    }

    [Fact]
    public void Reader_rejects_duplicate_wish_ids_even_when_ordinals_differ()
    {
        var source = Payload
            .Replace("LETTER_ID", LetterId, StringComparison.Ordinal)
            .Replace("REQUEST_ID", RequestId, StringComparison.Ordinal)
            .Replace(
                "\"originalQuantityText\":\"two, maybe\"}",
                "\"originalQuantityText\":\"two, maybe\"},{\"wishId\":\"00000000-0000-4000-8000-000000000201\",\"ordinal\":2,\"originalText\":\"train\",\"originalQuantityText\":null}",
                StringComparison.Ordinal);

        Assert.Throws<ChildrenCloudEventException>(
            () => new ChildrenCloudEventReader().Read(Encoding.UTF8.GetBytes(source)));
    }

    [Fact]
    public void Reader_rejects_missing_nullable_quantity_property()
    {
        var source = Payload
            .Replace("LETTER_ID", LetterId, StringComparison.Ordinal)
            .Replace("REQUEST_ID", RequestId, StringComparison.Ordinal)
            .Replace(",\"originalQuantityText\":\"two, maybe\"", string.Empty, StringComparison.Ordinal);

        Assert.Throws<ChildrenCloudEventException>(
            () => new ChildrenCloudEventReader().Read(Encoding.UTF8.GetBytes(source)));
    }

    [Fact]
    public void Reader_rejects_legacy_v1_instead_of_upcasting_it()
    {
        var source = Payload
            .Replace("LETTER_ID", LetterId, StringComparison.Ordinal)
            .Replace("REQUEST_ID", RequestId, StringComparison.Ordinal)
            .Replace("children.letter-submitted.v2", "children.letter-submitted.v1", StringComparison.Ordinal);

        Assert.Throws<ChildrenCloudEventException>(
            () => new ChildrenCloudEventReader().Read(Encoding.UTF8.GetBytes(source)));
    }
}
