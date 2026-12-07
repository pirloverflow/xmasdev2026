using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text;
using Json.Schema;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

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
    public void Published_children_v2_example_is_accepted_by_the_reader()
    {
        var examplesText = File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "Contracts", "integration-events.examples.json"));
        var examples = JsonNode.Parse(examplesText)!.AsArray();
        var example = examples.Single(node =>
            node?["type"]?.GetValue<string>() == ChildrenLetterSubmittedV2.EventType)!;

        var result = new ChildrenCloudEventReader().Read(Encoding.UTF8.GetBytes(example.ToJsonString()));

        Assert.Equal(Guid.Parse(example["id"]!.GetValue<string>()), result.EventId);
        Assert.Equal(Guid.Parse(example["data"]!["letterId"]!.GetValue<string>()), result.Registration.LetterId);
        Assert.Single(result.Registration.Wishes);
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
