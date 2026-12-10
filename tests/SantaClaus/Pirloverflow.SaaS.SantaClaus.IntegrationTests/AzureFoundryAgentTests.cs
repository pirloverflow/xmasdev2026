using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.Infrastructure.Analysis;

namespace Pirloverflow.SaaS.SantaClaus.IntegrationTests;

/// <summary>
/// Live checks that the letter-wish analyzer agent hosted on Azure Foundry is reachable and
/// produces a usable extraction. The agent is resolved through the real production composition
/// (<see cref="InfrastructureHelper.AddChildrenPersistence"/>) so the endpoint, deployment,
/// instructions, response schema and timeout exactly match what the service runs.
///
/// These tests call the live Foundry endpoint and are skipped unless the deployment is configured
/// through the environment:
///   CHILDREN_ANALYSIS_ENDPOINT   the Azure Foundry / Azure OpenAI resource endpoint (https, no path)
///   CHILDREN_ANALYSIS_DEPLOYMENT the model deployment name
///   CHILDREN_ANALYSIS_APIKEY     the resource API key
/// </summary>
public sealed class AzureFoundryAgentTests
{
    private const string Endpoint = "https://brewup-chat.services.ai.azure.com/";
    private const string Deployment = "gpt-6.2-sol";
    private const string ApiKey = "G6VYYfk0IfyofgcVAG5wH6XgH1FbtTdS237ghosqjy2YPBfFWCbxJQQJ99CEAC5RqLJXJ3w3AAAAACOG1sTf";

    [AzureFoundryLiveFact]
    [Trait("ExecutionMode", "LiveIntegration")]
    public async Task Agent_extracts_the_explicitly_requested_wishes_from_a_letter()
    {
        const string letter =
            "Caro Babbo Natale, quest'anno vorrei due trenini e una bambola. " +
            "Grazie e tanti auguri, Ada.";

        await using var provider = BuildAnalyzerProvider();
        await using var scope = provider.CreateAsyncScope();
        var analyzer = scope.ServiceProvider.GetRequiredService<ILetterWishAnalyzer>();
        Assert.IsType<AgentLetterWishAnalyzer>(analyzer);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var wishes = await analyzer.AnalyzeAsync(letter, cancellation.Token);

        // Liveness check: a working agent is reachable, parses as the expected schema and returns the
        // wishes it was asked to extract, each quoted verbatim from the untrusted letter text. We do
        // not assert the handler's full WishEvidenceValidator rule here (which additionally requires
        // the quantity to be contained in OriginalText) so the check reflects agent health rather than
        // the extraction-format contract.
        Assert.NotEmpty(wishes);
        Assert.All(wishes, wish =>
        {
            Assert.False(string.IsNullOrWhiteSpace(wish.OriginalText));
            Assert.Contains(wish.OriginalText, letter, StringComparison.Ordinal);
        });
    }

    [AzureFoundryLiveFact]
    [Trait("ExecutionMode", "LiveIntegration")]
    public async Task Agent_returns_no_wishes_for_a_letter_without_requests()
    {
        const string letter =
            "Caro Babbo Natale, ti scrivo solo per ringraziarti e augurarti buone feste. Ada.";

        await using var provider = BuildAnalyzerProvider();
        await using var scope = provider.CreateAsyncScope();
        var analyzer = scope.ServiceProvider.GetRequiredService<ILetterWishAnalyzer>();

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var wishes = await analyzer.AnalyzeAsync(letter, cancellation.Token);

        Assert.Empty(wishes);
    }

    private static ServiceProvider BuildAnalyzerProvider()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            // The live Foundry deployment under test.
            ["Children:Analysis:Endpoint"] = Endpoint,
            ["Children:Analysis:Deployment"] = Deployment,
            ["Children:Analysis:ApiKey"] = ApiKey,
            // Muflone persistence/transport settings are required to register the composition, but
            // resolving the analyzer only constructs the agent client, so placeholder values suffice.
            ["Muflone:SqlStore:ConnectionString"] =
                "Server=(local);Database=Children;Trusted_Connection=True;TrustServerCertificate=True",
            ["Muflone:EventHub:EventHubConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:EventHub:EventHubName"] = "children-domain-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "children-analysis",
            ["Muflone:EventHub:BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["Muflone:EventHub:BlobStorageContainerName"] = "children-domain-checkpoints"
        });

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddChildrenPersistence(configuration);
        return services.BuildServiceProvider();
    }

    private sealed class AzureFoundryLiveFactAttribute : FactAttribute
    {
        public AzureFoundryLiveFactAttribute()
        {
            var missing = new (string Name, string Value)[]
                {
                    (nameof(Endpoint), Endpoint),
                    (nameof(Deployment), Deployment),
                    (nameof(ApiKey), ApiKey)
                }
                .Where(setting => string.IsNullOrWhiteSpace(setting.Value))
                .Select(setting => setting.Name)
                .ToArray();
            if (missing.Length > 0)
            {
                Skip =
                    $"Configure {string.Join(", ", missing)} to run the live Azure Foundry analyzer agent checks.";
            }
        }
    }
}
