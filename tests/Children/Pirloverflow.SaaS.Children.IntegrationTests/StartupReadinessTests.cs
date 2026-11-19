using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class StartupReadinessTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task Broker_unavailable_does_not_block_database_commit_and_host_boundaries_are_preserved()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var description = JsonDocument.Parse(await fixture.DescribeAsync());
        AssertHostBoundaries(description.RootElement);

        await fixture.StopResourceAsync("servicebus");
        try
        {
            using var health = await api.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);

            var requestId = Guid.NewGuid();
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
            {
                Content = JsonContent.Create(new
                {
                    childName = "Bambino Offline",
                    childEmail = "offline@example.invalid",
                    text = "Il broker è temporaneamente indisponibile."
                })
            };
            request.Headers.Add("Idempotency-Key", requestId.ToString("D"));
            using var response = await api.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            var snapshot = await probe.GetFromJsonAsync<ReadinessSnapshot>($"/snapshot/{requestId:D}");
            Assert.NotNull(snapshot);
            Assert.Equal(1, snapshot.RequestCount);
            Assert.Equal(1, snapshot.LetterCount);
            Assert.Equal(1, snapshot.EventCount);
            Assert.Equal(1, snapshot.DeliveryCount);
            Assert.Equal("Pending", snapshot.DeliveryState);
            Assert.Contains(snapshot.AppliedMigrations, migration =>
                migration.Contains("InitialChildren", StringComparison.Ordinal));
        }
        finally
        {
            await fixture.StartResourceAsync("servicebus");
            await fixture.WaitForResourceAsync("servicebus");
        }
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

            Assert.Equal("FailedToStart", migrations.GetProperty("state").GetString());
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
        var sql = FindResource(resources, "sql");
        var emulatorSql = FindResource(resources, "servicebus-mssql");

        var apiWaitsFor = GetRelatedDisplayNames(resources, api, "WaitFor");
        Assert.Contains("saas", apiWaitsFor);
        Assert.Contains("children-migrations", apiWaitsFor);
        Assert.DoesNotContain("servicebus", apiWaitsFor);

        var webDependencies = GetRelatedDisplayNames(resources, web, "Reference")
            .Concat(GetRelatedDisplayNames(resources, web, "WaitFor"))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["children-webapi"], webDependencies);
        Assert.DoesNotContain(web.GetProperty("environment").EnumerateObject(), property =>
            property.Name.Contains("SqlServer", StringComparison.OrdinalIgnoreCase)
            || property.Name.Contains("ServiceBus", StringComparison.OrdinalIgnoreCase));

        Assert.Contains("2025-latest", sql.GetProperty("source").GetString(), StringComparison.Ordinal);
        Assert.Contains("mssql/server:2022-latest", emulatorSql.GetProperty("source").GetString(), StringComparison.Ordinal);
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

    private sealed record ReadinessSnapshot(
        int RequestCount,
        int LetterCount,
        int EventCount,
        int DeliveryCount,
        string? DeliveryState,
        string[] AppliedMigrations);
}
