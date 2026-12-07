using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class StartupReadinessTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task Database_is_ready_and_host_boundaries_are_preserved()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var description = JsonDocument.Parse(await fixture.DescribeAsync());
        AssertHostBoundaries(description.RootElement);

        using var health = await api.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    private static void AssertHostBoundaries(JsonElement document)
    {
        var resources = document.GetProperty("resources").EnumerateArray().ToArray();
        var api = FindResource(resources, "children-webapi");
        var web = FindResource(resources, "children-web");
        var apiWaitsFor = GetRelatedDisplayNames(resources, api, "WaitFor");
        Assert.DoesNotContain("children-migrations", apiWaitsFor);
        Assert.DoesNotContain(resources, resource =>
            resource.TryGetProperty("displayName", out var name) && name.GetString() == "children-migrations");

        var apiEnvironment = api.GetProperty("environment").EnumerateObject().ToArray();
        Assert.Contains(apiEnvironment, property => property.Name == "Muflone__SqlStore__ConnectionString");
        Assert.Contains(apiEnvironment, property => property.Name == "Muflone__EventHub__EventHubConnectionString");
        Assert.Contains(apiEnvironment, property => property.Name == "Muflone__EventHub__BlobStorageConnectionString");
        Assert.DoesNotContain(apiEnvironment, property => property.Name == "ConnectionStrings__SqlServer");
        Assert.DoesNotContain(apiEnvironment, property => property.Name == "ConnectionStrings__SqlServerMigrations");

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
