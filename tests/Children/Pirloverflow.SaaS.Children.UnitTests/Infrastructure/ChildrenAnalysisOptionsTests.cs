using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class ChildrenAnalysisOptionsTests
{
    [Fact]
    public void Validator_accepts_the_approved_analysis_configuration()
    {
        var options = new ChildrenAnalysisOptions
        {
            Endpoint = "https://example.openai.azure.com/",
            Deployment = "synthetic-deployment",
            Revision = "2026-11"
        };

        var result = new ChildrenAnalysisOptionsValidator().Validate(Options.DefaultName, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validator_rejects_missing_provider_configuration_and_invalid_lease_budget()
    {
        var options = new ChildrenAnalysisOptions
        {
            Endpoint = "http://example.test/",
            Deployment = " ",
            Revision = new string('r', 129),
            LeaseSeconds = 60,
            MaxAttemptsPerCycle = 9,
            InitialBackoffSeconds = 4,
            MaximumBackoffSeconds = 61,
            IdleDelaySeconds = 2
        };

        var result = new ChildrenAnalysisOptionsValidator().Validate(Options.DefaultName, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("Endpoint", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("Deployment", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("Revision", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("LeaseSeconds", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("MaxAttemptsPerCycle", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("backoff", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("IdleDelaySeconds", StringComparison.Ordinal));
    }
}
