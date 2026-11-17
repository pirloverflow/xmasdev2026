using System.Net;
using Pirloverflow.SaaS.SantaClaus.IntegrationTests.Fixtures;

namespace Pirloverflow.SaaS.SantaClaus.IntegrationTests;

public sealed class LiveIntegrationTests
{
    [LiveIntegrationFact]
    [Trait("ExecutionMode", "LiveIntegration")]
    public async Task Isolated_sql_server_and_emulators_start_with_the_application_composition()
    {
        await using var fixture = new SantaClausFixture();
        await fixture.InitializeAsync();
        using var client = new HttpClient();

        using var response = await client.GetAsync(new Uri(fixture.SantaClausWebApiUri, "/health"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
