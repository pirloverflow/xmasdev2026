using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class AspireCliConfigurationTests
{
    private const string OwnershipConfirmation =
        "I_CONFIRM_ALL_SQL_EVENT_HUB_BLOB_AND_SANTACLAUS_RESOURCES_ARE_DEDICATED_TO_THIS_TEST_RUN";

    [Fact]
    public void Azure_test_configuration_does_not_require_legacy_sql_server_parameters()
    {
        using var environment = SetRequiredEnvironment();
        Environment.SetEnvironmentVariable("CHILDREN_TEST_EXISTING_SQL_SERVER_NAME", null);
        Environment.SetEnvironmentVariable("CHILDREN_TEST_EXISTING_SQL_SERVER_RESOURCE_GROUP", null);

        AspireCli.ValidateAzureTestEnvironment();
    }

    [Fact]
    public void Migrations_connection_is_only_required_when_santaclaus_is_enabled()
    {
        using var environment = SetRequiredEnvironment();
        Environment.SetEnvironmentVariable("CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION", null);
        AspireCli.ValidateAzureTestEnvironment();

        Environment.SetEnvironmentVariable("SANTACLAUS_RUN_LIVE_INTEGRATION", "true");
        var exception = Assert.Throws<InvalidOperationException>(AspireCli.ValidateAzureTestEnvironment);

        Assert.Contains("CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CHILDREN_TEST_SQL_RUNTIME_CONNECTION")]
    [InlineData("CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING")]
    [InlineData("CHILDREN_TEST_BLOB_CONNECTION_STRING")]
    [InlineData("CHILDREN_TEST_EVENT_HUB_NAME")]
    [InlineData("CHILDREN_TEST_EVENT_HUB_CONSUMER_GROUP")]
    [InlineData("CHILDREN_TEST_BLOB_CONTAINER_NAME")]
    [InlineData("CHILDREN_TEST_SNAPSHOT_SIZE")]
    public void Missing_Muflone_test_settings_fail_closed(string name)
    {
        using var environment = SetRequiredEnvironment();
        Environment.SetEnvironmentVariable(name, null);

        var exception = Assert.Throws<InvalidOperationException>(AspireCli.GetAppHostEnvironment);
        Assert.Contains(name, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AppHost_environment_uses_explicit_test_settings()
    {
        using var environment = SetRequiredEnvironment();
        var settings = AspireCli.GetAppHostEnvironment();

        Assert.Equal("runtime-connection", settings["ConnectionStrings__SqlServer"]);
        Assert.Equal("hub-connection", settings["ConnectionStrings__ChildrenDomainEventHub"]);
        Assert.Equal("blob-connection", settings["ConnectionStrings__ChildrenDomainCheckpointBlob"]);
        Assert.Equal("test-hub", settings["Parameters__mufloneEventHubName"]);
        Assert.Equal("test-group", settings["Parameters__mufloneEventHubConsumerGroup"]);
        Assert.Equal("test-container", settings["Parameters__mufloneBlobContainerName"]);
        Assert.Equal("1000", settings["Parameters__mufloneSnapshotSize"]);
        Assert.Equal("true", settings["CHILDREN_TEST_EXCLUDE_SANTACLAUS"]);
        Assert.Equal("false", settings["CHILDREN_STREAMING_ADAPTER_ENABLED"]);
        Assert.DoesNotContain("ConnectionStrings__SqlServerMigrations", settings.Keys);
        Assert.DoesNotContain("Parameters__cesMasterKeyPassword", settings.Keys);
    }

    [Fact]
    public void AppHost_environment_passes_migrations_connection_when_santaclaus_is_enabled()
    {
        using var environment = SetRequiredEnvironment();
        Environment.SetEnvironmentVariable("SANTACLAUS_RUN_LIVE_INTEGRATION", "true");

        var settings = AspireCli.GetAppHostEnvironment();
        Assert.Equal("false", settings["CHILDREN_TEST_EXCLUDE_SANTACLAUS"]);
        Assert.Equal("migrations-connection", settings["ConnectionStrings__SqlServerMigrations"]);
    }

    [Fact]
    public void Copied_apphost_does_not_use_original_user_secrets()
    {
        const string source = "#:property UserSecretsId=real-id\r\nbuilder.Build().Run();\r\n";
        var isolated = AspireFixture.IsolateUserSecrets(source, "test-id");
        Assert.Equal("#:property UserSecretsId=children-test-test-id\r\nbuilder.Build().Run();\r\n", isolated);
    }

    [Fact]
    public void Copied_apphost_requires_exactly_one_user_secrets_id()
    {
        Assert.Throws<InvalidOperationException>(() => AspireFixture.IsolateUserSecrets("builder.Build().Run();", "test-id"));
        Assert.Throws<InvalidOperationException>(() => AspireFixture.IsolateUserSecrets(
            "#:property UserSecretsId=one\n#:property UserSecretsId=two\n", "test-id"));
    }

    [Fact]
    public void Ownership_confirmation_is_required_before_creating_environment()
    {
        using var environment = SetRequiredEnvironment();
        Environment.SetEnvironmentVariable("CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION", null);
        var exception = Assert.Throws<InvalidOperationException>(AspireCli.GetAppHostEnvironment);
        Assert.Contains("CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION", exception.Message, StringComparison.Ordinal);
    }

    private static IDisposable SetRequiredEnvironment()
    {
        var values = new Dictionary<string, string?>
        {
            ["CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION"] = OwnershipConfirmation,
            ["CHILDREN_TEST_AZURE_SUBSCRIPTION_ID"] = "subscription-id",
            ["CHILDREN_TEST_AZURE_TENANT_ID"] = "tenant-id",
            ["CHILDREN_TEST_SQL_RUNTIME_CONNECTION"] = "runtime-connection",
            ["CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION"] = "migrations-connection",
            ["CHILDREN_TEST_SQL_PROBE_CONNECTION"] = "probe-connection",
            ["CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING"] = "hub-connection",
            ["CHILDREN_TEST_BLOB_CONNECTION_STRING"] = "blob-connection",
            ["CHILDREN_TEST_EVENT_HUB_NAME"] = "test-hub",
            ["CHILDREN_TEST_EVENT_HUB_CONSUMER_GROUP"] = "test-group",
            ["CHILDREN_TEST_BLOB_CONTAINER_NAME"] = "test-container",
            ["CHILDREN_TEST_SNAPSHOT_SIZE"] = "1000",
            ["SANTACLAUS_RUN_LIVE_INTEGRATION"] = "false",
            ["CHILDREN_TEST_STREAMING_ADAPTER_ENABLED"] = "false"
        };
        var originalValues = values.Keys
            .Concat(
            [
                "CHILDREN_TEST_EXISTING_SQL_SERVER_NAME",
                "CHILDREN_TEST_EXISTING_SQL_SERVER_RESOURCE_GROUP"
            ])
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(name => name, Environment.GetEnvironmentVariable, StringComparer.Ordinal);

        foreach (var (name, value) in values)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        return new EnvironmentRestore(originalValues);
    }

    private sealed class EnvironmentRestore(IReadOnlyDictionary<string, string?> originalValues) : IDisposable
    {
        public void Dispose()
        {
            foreach (var (name, value) in originalValues)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }
    }
}
