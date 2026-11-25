using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class AspireCliConfigurationTests
{
    private const string OwnershipConfirmation =
        "I_CONFIRM_THE_CHILDREN_SQL_AND_EVENT_HUB_ARE_DEDICATED_TO_THIS_TEST_RUN";

    [Fact]
    public void Azure_test_configuration_does_not_require_legacy_sql_server_parameters()
    {
        using var environment = SetRequiredEnvironment();
        Environment.SetEnvironmentVariable("CHILDREN_TEST_EXISTING_SQL_SERVER_NAME", null);
        Environment.SetEnvironmentVariable("CHILDREN_TEST_EXISTING_SQL_SERVER_RESOURCE_GROUP", null);

        AspireCli.ValidateAzureTestEnvironment();
    }

    [Fact]
    public void Missing_runtime_or_migrations_connection_fails_with_the_setting_name()
    {
        using var environment = SetRequiredEnvironment();
        Environment.SetEnvironmentVariable("CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION", null);

        var exception = Assert.Throws<InvalidOperationException>(AspireCli.ValidateAzureTestEnvironment);

        Assert.Contains("CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION", exception.Message, StringComparison.Ordinal);
    }

    private static IDisposable SetRequiredEnvironment()
    {
        var values = new Dictionary<string, string?>
        {
            ["CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION"] = OwnershipConfirmation,
            ["CHILDREN_TEST_AZURE_SUBSCRIPTION_ID"] = "subscription-id",
            ["CHILDREN_TEST_AZURE_TENANT_ID"] = "tenant-id",
            ["CHILDREN_TEST_EVENT_HUB_NAMESPACE"] = "children-test-namespace",
            ["CHILDREN_TEST_SQL_RUNTIME_CONNECTION"] = "runtime-connection",
            ["CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION"] = "migrations-connection",
            ["CHILDREN_TEST_SQL_PROBE_CONNECTION"] = "probe-connection",
            ["CHILDREN_TEST_CES_MASTER_KEY_PASSWORD"] = "test-password",
            ["CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING"] = "probe-eventhub-connection"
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
