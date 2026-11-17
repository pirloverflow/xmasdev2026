using Pirloverflow.SaaS.Children.Testing;
using Xunit;

namespace Pirloverflow.SaaS.SantaClaus.IntegrationTests.Fixtures;

public sealed class SantaClausFixture : IAsyncLifetime
{
    private static readonly string[] RequiredConfiguration =
    [
        "SANTA_TENANT_ID",
        "SANTA_WEB_CLIENT_ID",
        "SANTA_API_CLIENT_ID",
        "SANTA_API_SCOPE",
        "SANTA_WEB_CERT_THUMBPRINT",
        "SANTA_AI_DEPLOYMENT"
    ];

    private readonly AspireFixture _aspireFixture = new();

    public Uri ChildrenWebApiUri => _aspireFixture.ChildrenWebApiUri;

    public Uri ChildrenWebUri => _aspireFixture.ChildrenWebUri;

    public Uri SantaClausWebApiUri =>
        _aspireFixture.SantaClausWebApiUri
        ?? throw new InvalidOperationException("The live SantaClaus API was not started.");

    public Task InitializeAsync()
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable("SANTACLAUS_RUN_LIVE_INTEGRATION"),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Set SANTACLAUS_RUN_LIVE_INTEGRATION=true to select the isolated SQL Server/emulator integration fixture.");
        }

        var missing = RequiredConfiguration
            .Where(name => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)))
            .ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"Live integration prerequisites are missing: {string.Join(", ", missing)}.");
        }

        return InitializeAspireAsync();
    }

    public Task DisposeAsync() => _aspireFixture.DisposeAsync();

    private async Task InitializeAspireAsync()
    {
        try
        {
            await _aspireFixture.InitializeAsync();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                "The isolated live fixture requires Aspire CLI 13.6.5 and a working Docker-compatible container engine.",
                exception);
        }
    }

}

public sealed class LiveIntegrationFactAttribute : FactAttribute
{
    public LiveIntegrationFactAttribute()
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable("SANTACLAUS_RUN_LIVE_INTEGRATION"),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            Skip = "Set SANTACLAUS_RUN_LIVE_INTEGRATION=true to select the isolated SQL Server/emulator integration fixture.";
        }
    }
}
