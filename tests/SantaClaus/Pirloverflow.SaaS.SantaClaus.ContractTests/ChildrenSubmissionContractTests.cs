using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.SantaClaus.ContractTests;

public sealed class ChildrenSubmissionContractTests
{
    private static readonly Lazy<JsonSchema> ContractSchema = new(() =>
    {
        var schemaText = File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "Contracts", "integration-events.schema.json"));
        return JsonSchema.FromText(schemaText);
    });

    [Fact]
    public void Published_examples_validate_against_the_draft_2020_12_contract()
    {
        var examplesText = File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "Contracts", "integration-events.examples.json"));
        var examples = JsonNode.Parse(examplesText)!.AsArray();

        foreach (var example in examples)
        {
            using var document = JsonDocument.Parse(example!.ToJsonString());
            var result = ContractSchema.Value.Evaluate(document.RootElement);
            Assert.True(result.IsValid, result.ToString());
        }
    }

    [Fact]
    public void Children_v2_serializer_emits_a_schema_valid_cloud_event()
    {
        var submitted = new ChildrenLetterSubmittedV2(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            new ChildrenRegistrationV2(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                2026,
                "Synthetic",
                "child@example.invalid",
                "Original letter",
                [new RegisteredWishV2(Guid.NewGuid(), 1, "A train", "two?")]));
        var serialized = new ChildrenIntegrationEventSerializer().Serialize(submitted);
        using var document = JsonDocument.Parse(serialized.PayloadUtf8);

        var result = ContractSchema.Value.Evaluate(document.RootElement);

        Assert.True(result.IsValid, result.ToString());
    }

    [Fact]
    public void Version_one_contract_remains_a_distinct_immutable_type()
    {
        Assert.Equal(1, new ChildrenLetterSubmittedV1(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ChildrenLetterSubmittedData("Synthetic", "child@example.invalid", "Original"))
            .SchemaVersion);
        Assert.Equal("children.letter-submitted.v1", ChildrenLetterSubmittedV1.EventType);
        Assert.DoesNotContain(
            typeof(ChildrenLetterSubmittedV1).GetProperties(),
            property => property.SetMethod is { IsPublic: true } setter
                && !setter.ReturnParameter.GetRequiredCustomModifiers()
                    .Contains(typeof(System.Runtime.CompilerServices.IsExternalInit)));
    }
}
