using System.Net;
using Pirloverflow.SaaS.SantaClaus.EndToEndTests.Fixtures;

namespace Pirloverflow.SaaS.SantaClaus.EndToEndTests;

public sealed class DeterministicUiTests
{
    [Fact]
    [Trait("ExecutionMode", "DeterministicUi")]
    public async Task Santa_web_host_renders_with_a_test_only_authenticated_identity()
    {
        await using var factory = new SantaWebFactory();
        await factory.StartAsync();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
