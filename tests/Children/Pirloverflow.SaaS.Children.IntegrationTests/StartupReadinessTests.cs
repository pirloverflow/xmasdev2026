using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class StartupReadinessTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task Configured_CES_is_ready_and_host_boundaries_are_preserved()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var description = JsonDocument.Parse(await fixture.DescribeAsync());
        AssertHostBoundaries(description.RootElement);

        using var health = await api.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task Failed_migration_prevents_api_readiness_and_receipt_endpoint()
    {
        var failingFixture = new AspireFixture();
        try
        {
            await failingFixture.InitializeWithMigrationFailureAsync();
            using var description = JsonDocument.Parse(await failingFixture.DescribeAsync());
            var resources = description.RootElement.GetProperty("resources").EnumerateArray().ToArray();
            var migrations = FindResource(resources, "children-migrations");
            var api = FindResource(resources, "children-webapi");

            Assert.Contains(migrations.GetProperty("state").GetString(), new[] { "Exited", "FailedToStart" });
            Assert.Equal("FailedToStart", api.GetProperty("state").GetString());
            Assert.Empty(api.GetProperty("urls").EnumerateArray());
        }
        finally
        {
            await failingFixture.DisposeAsync();
        }
    }

    private static void AssertHostBoundaries(JsonElement document)
    {
        var resources = document.GetProperty("resources").EnumerateArray().ToArray();
        var api = FindResource(resources, "children-webapi");
        var web = FindResource(resources, "children-web");
        var migrations = FindResource(resources, "children-migrations");
        var apiWaitsFor = GetRelatedDisplayNames(resources, api, "WaitFor");
        Assert.Contains("children-migrations", apiWaitsFor);

        var apiEnvironment = api.GetProperty("environment").EnumerateObject().ToArray();
        var migrationsEnvironment = migrations.GetProperty("environment").EnumerateObject().ToArray();
        Assert.Contains(apiEnvironment, property => property.Name == "ConnectionStrings__SqlServer");
        Assert.DoesNotContain(apiEnvironment, property => property.Name == "ConnectionStrings__SqlServerMigrations");
        Assert.Contains(migrationsEnvironment, property => property.Name == "ConnectionStrings__SqlServer");
        Assert.DoesNotContain(migrationsEnvironment, property => property.Name == "ConnectionStrings__SqlServerMigrations");

        var webDependencies = GetRelatedDisplayNames(resources, web, "Reference")
            .Concat(GetRelatedDisplayNames(resources, web, "WaitFor"))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["children-webapi"], webDependencies);
        Assert.DoesNotContain(web.GetProperty("environment").EnumerateObject(), property =>
            property.Name.Contains("SqlServer", StringComparison.OrdinalIgnoreCase)
            || property.Name.Contains("ServiceBus", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(api.GetProperty("environment").EnumerateObject(), property =>
            property.Name.Contains("SqlServerMigrations", StringComparison.OrdinalIgnoreCase)
            || property.Name.Contains("CES_MASTER_KEY_PASSWORD", StringComparison.OrdinalIgnoreCase)
            || property.Name.Contains("ServiceBus", StringComparison.OrdinalIgnoreCase));
    }

    private static string[] GetRelatedDisplayNames(JsonElement[] resources, JsonElement resource, string relationshipType) =>
        resource.GetProperty("relationships").EnumerateArray()
            .Where(relationship => relationship.GetProperty("type").GetString() == relationshipType)
            .Select(relationship => relationship.GetProperty("resourceName").GetString())
            .OfType<string>()
            .Select(name => resources.FirstOrDefault(candidate =>
                candidate.GetProperty("name").GetString() == name
                || candidate.GetProperty("displayName").GetString() == name))
            .Where(candidate => candidate.ValueKind == JsonValueKind.Object)
            .Select(candidate => candidate.GetProperty("displayName").GetString()!)
            .ToArray();

    private static JsonElement FindResource(IEnumerable<JsonElement> resources, string displayName) =>
        resources.FirstOrDefault(resource =>
            resource.GetProperty("displayName").GetString() == displayName);

    private static HttpClient CreateLocalClient(Uri endpoint)
    {
        if (!endpoint.IsLoopback && !endpoint.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Aspire test endpoints must be local.");
        }

        return new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        })
        {
            BaseAddress = endpoint
        };
    }
}
