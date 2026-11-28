using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class ChildrenStreamingAdapterOptionsTests
{
    [Fact]
    public void Validator_accepts_distinct_hubs_and_dedicated_checkpoint_container()
    {
        var result = new ChildrenStreamingAdapterOptionsValidator().Validate(
            Options.DefaultName,
            ValidOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validator_rejects_same_source_and_target_or_embedded_checkpoint_credentials()
    {
        var options = ValidOptions();
        options.TargetNamespace = options.SourceNamespace;
        options.TargetHub = options.SourceHub;
        options.CheckpointContainerUri += "?sig=not-allowed";
        options.ConsumerGroup = "default";

        var result = new ChildrenStreamingAdapterOptionsValidator().Validate(
            Options.DefaultName,
            options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("different Event Hubs", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("ConsumerGroup", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("container URI", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_rejects_wrong_hubs_checkpoint_container_and_reassembly_limits()
    {
        var options = ValidOptions();
        options.SourceHub = "legacy-source";
        options.CheckpointContainerUri =
            "https://childrenstorage.blob.core.windows.net/other/children-streaming-adapter-checkpoints";
        options.MaximumBufferedBytes++;

        var result = new ChildrenStreamingAdapterOptionsValidator().Validate(
            Options.DefaultName,
            options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("SourceHub", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("container URI", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("reassembly limits", StringComparison.Ordinal));
    }

    private static ChildrenStreamingAdapterOptions ValidOptions() => new()
    {
        SourceNamespace = "children-source.servicebus.windows.net",
        SourceHub = "children-letter-submitted-v1",
        TargetNamespace = "children-target.servicebus.windows.net",
        TargetHub = "children-letters",
        ConsumerGroup = "children-streaming-adapter",
        CheckpointContainer = "children-streaming-adapter-checkpoints",
        CheckpointContainerUri = "https://childrenstorage.blob.core.windows.net/children-streaming-adapter-checkpoints",
        SourceDatabaseName = "saas"
    };
}
