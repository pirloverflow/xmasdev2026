using Azure.Identity;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Infrastructure.Analysis;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class AgentFrameworkAnalysisTests
{
    [LiveChildrenAnalysisFact]
    public async Task Configured_Azure_OpenAI_returns_synthetic_positive_and_empty_results()
    {
        var endpoint = RequiredSetting("CHILDREN_AI_ENDPOINT");
        var deployment = RequiredSetting("CHILDREN_AI_DEPLOYMENT");
        var revision = RequiredSetting("CHILDREN_ANALYSIS_REVISION");
        var options = new ChildrenAnalysisOptions
        {
            Endpoint = endpoint,
            Deployment = deployment,
            Revision = revision
        };
        var validation = new ChildrenAnalysisOptionsValidator().Validate(null, options);
        Assert.True(
            validation.Succeeded,
            validation.Failures is { } failures
                ? string.Join(Environment.NewLine, failures)
                : "Analysis options are invalid.");

        var analyzer = new AgentFrameworkLetterWishAnalyzer(
            Options.Create(options),
            new DefaultAzureCredential());

        var positive = await analyzer.AnalyzeAsync(
            "Dear Santa, I wish for two books and a red bicycle. Thank you.",
            CancellationToken.None);
        Assert.Equal(WishAnalysisOutcome.Success, positive.Outcome);
        Assert.Contains(positive.Wishes, wish =>
            wish.OriginalText == "two books" && wish.OriginalQuantityText == "two");
        Assert.Contains(positive.Wishes, wish =>
            wish.OriginalText == "a red bicycle" && wish.OriginalQuantityText is null);

        var empty = await analyzer.AnalyzeAsync(
            "Dear Santa, thank you for the holidays. Please say hello to Rudolph.",
            CancellationToken.None);
        Assert.Equal(WishAnalysisOutcome.Success, empty.Outcome);
        Assert.Empty(empty.Wishes);
    }

    private static string RequiredSetting(string name) =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))
            ? Environment.GetEnvironmentVariable(name)!
            : throw new InvalidOperationException(
                $"The live AI gate was enabled, but required setting '{name}' is missing.");
}

public sealed class LiveChildrenAnalysisFactAttribute : FactAttribute
{
    public LiveChildrenAnalysisFactAttribute()
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable("CHILDREN_RUN_LIVE_AI_ANALYSIS"),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            Skip = "Set CHILDREN_RUN_LIVE_AI_ANALYSIS=true with owned Azure OpenAI credentials to execute the real-provider gate.";
        }
    }
}
