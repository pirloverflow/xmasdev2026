using Microsoft.Extensions.Options;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configuration;

public sealed class ChildrenAnalysisOptions
{
    public const string SectionName = "Children:Analysis";

    public string? Endpoint { get; set; }

    public string? Deployment { get; set; }

    public string? Revision { get; set; }

    public int TimeoutSeconds { get; set; } = 60;

    public int LeaseSeconds { get; set; } = 120;

    public int MaxAttemptsPerCycle { get; set; } = 8;

    public int InitialBackoffSeconds { get; set; } = 5;

    public int MaximumBackoffSeconds { get; set; } = 60;

    public int IdleDelaySeconds { get; set; } = 1;

    public int RegistrationRecoveryBatchSize { get; set; } = 64;

    public int RegistrationRecoveryIdleDelaySeconds { get; set; } = 1;
}

public sealed class ChildrenAnalysisOptionsValidator : IValidateOptions<ChildrenAnalysisOptions>
{
    public ValidateOptionsResult Validate(string? name, ChildrenAnalysisOptions options)
    {
        var failures = new List<string>();
        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps)
        {
            failures.Add("Children:Analysis:Endpoint must be an absolute HTTPS URI.");
        }

        if (string.IsNullOrWhiteSpace(options.Deployment))
        {
            failures.Add("Children:Analysis:Deployment is required.");
        }

        if (string.IsNullOrWhiteSpace(options.Revision)
            || options.Revision.Length > 128)
        {
            failures.Add("Children:Analysis:Revision is required and must be at most 128 characters.");
        }

        if (options.TimeoutSeconds != 60)
        {
            failures.Add("Children:Analysis:TimeoutSeconds must be 60.");
        }

        if (options.LeaseSeconds != 120 || options.TimeoutSeconds >= options.LeaseSeconds)
        {
            failures.Add("Children:Analysis:LeaseSeconds must be 120 and exceed TimeoutSeconds.");
        }

        if (options.MaxAttemptsPerCycle != 8)
        {
            failures.Add("Children:Analysis:MaxAttemptsPerCycle must be 8.");
        }

        if (options.InitialBackoffSeconds < 5
            || options.MaximumBackoffSeconds > 60
            || options.MaximumBackoffSeconds < options.InitialBackoffSeconds)
        {
            failures.Add("Children:Analysis backoff must remain within 5 to 60 seconds.");
        }

        if (options.IdleDelaySeconds != 1)
        {
            failures.Add("Children:Analysis:IdleDelaySeconds must be 1.");
        }

        if (options.RegistrationRecoveryBatchSize <= 0)
        {
            failures.Add("Children:Analysis:RegistrationRecoveryBatchSize must be positive.");
        }

        if (options.RegistrationRecoveryIdleDelaySeconds <= 0)
        {
            failures.Add("Children:Analysis:RegistrationRecoveryIdleDelaySeconds must be positive.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
