using Microsoft.Extensions.Options;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configuration;

public sealed class ChildrenStreamingAdapterOptions
{
    public const string SectionName = "Children:StreamingAdapter";

    public string? SourceNamespace { get; set; }

    public string? SourceHub { get; set; }

    public string? TargetNamespace { get; set; }

    public string? TargetHub { get; set; }

    public string? ConsumerGroup { get; set; }

    public string? CheckpointContainer { get; set; }

    public string? CheckpointContainerUri { get; set; }

    public string? SourceDatabaseName { get; set; }

    public int MaximumIncompleteGroups { get; set; } = 128;

    public int MaximumBufferedBytes { get; set; } = 16 * 1024 * 1024;

    public int ReassemblyTimeoutSeconds { get; set; } = 120;

    public int InitialRetrySeconds { get; set; } = 5;

    public int MaximumRetrySeconds { get; set; } = 60;
}

public sealed class ChildrenStreamingAdapterOptionsValidator : IValidateOptions<ChildrenStreamingAdapterOptions>
{
    public ValidateOptionsResult Validate(string? name, ChildrenStreamingAdapterOptions options)
    {
        var failures = new List<string>();
        ValidateNamespace(options.SourceNamespace, "SourceNamespace", failures);
        ValidateNamespace(options.TargetNamespace, "TargetNamespace", failures);
        if (!string.Equals(options.SourceHub, "children-letter-submitted-v1", StringComparison.Ordinal))
        {
            failures.Add("Children:StreamingAdapter:SourceHub must be children-letter-submitted-v1.");
        }

        if (!string.Equals(options.TargetHub, "children-letters", StringComparison.Ordinal))
        {
            failures.Add("Children:StreamingAdapter:TargetHub must be children-letters.");
        }

        if (!string.IsNullOrWhiteSpace(options.SourceNamespace)
            && !string.IsNullOrWhiteSpace(options.SourceHub)
            && string.Equals(options.SourceNamespace, options.TargetNamespace, StringComparison.OrdinalIgnoreCase)
            && string.Equals(options.SourceHub, options.TargetHub, StringComparison.OrdinalIgnoreCase))
        {
            failures.Add("Children streaming source and target must be different Event Hubs.");
        }

        if (!string.Equals(options.ConsumerGroup, "children-streaming-adapter", StringComparison.Ordinal))
        {
            failures.Add("Children:StreamingAdapter:ConsumerGroup must be children-streaming-adapter.");
        }

        if (!string.Equals(options.CheckpointContainer, "children-streaming-adapter-checkpoints", StringComparison.Ordinal))
        {
            failures.Add("Children:StreamingAdapter:CheckpointContainer must be children-streaming-adapter-checkpoints.");
        }

        if (!Uri.TryCreate(options.CheckpointContainerUri, UriKind.Absolute, out var checkpointUri)
            || checkpointUri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(checkpointUri.Query)
            || !string.IsNullOrEmpty(checkpointUri.Fragment)
            || !string.IsNullOrEmpty(checkpointUri.UserInfo)
            || !string.Equals(
                checkpointUri.AbsolutePath.Trim('/'),
                options.CheckpointContainer,
                StringComparison.OrdinalIgnoreCase))
        {
            failures.Add("Children:StreamingAdapter:CheckpointContainerUri must be an HTTPS container URI without embedded credentials.");
        }

        if (string.IsNullOrWhiteSpace(options.SourceDatabaseName))
        {
            failures.Add("Children:StreamingAdapter:SourceDatabaseName is required.");
        }

        if (options.MaximumIncompleteGroups != 128
            || options.MaximumBufferedBytes != 16 * 1024 * 1024
            || options.ReassemblyTimeoutSeconds != 120)
        {
            failures.Add("Children streaming reassembly limits must be 128 groups, 16 MiB, and 120 seconds.");
        }

        if (options.InitialRetrySeconds < 5
            || options.MaximumRetrySeconds > 60
            || options.MaximumRetrySeconds < options.InitialRetrySeconds)
        {
            failures.Add("Children streaming retry must remain within 5 to 60 seconds.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateNamespace(string? value, string name, ICollection<string> failures)
    {
        if (string.IsNullOrWhiteSpace(value)
            || value.Contains("://", StringComparison.Ordinal)
            || value.Contains('/')
            || value.Contains('@'))
        {
            failures.Add($"Children:StreamingAdapter:{name} must be a namespace hostname without credentials or a scheme.");
        }
    }
}
