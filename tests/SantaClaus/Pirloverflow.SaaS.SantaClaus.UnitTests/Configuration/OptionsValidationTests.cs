using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.SantaClaus.UnitTests.Configuration;

public sealed class OptionsValidationTests
{
    [Fact]
    public void SantaClaus_local_transport_configuration_is_valid_without_live_coordinates()
    {
        var configuration = Configuration(
            ("ConnectionStrings:SqlServer", "Server=(local);Database=test;"),
            ("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "false"));
        var options = new SantaClausOptions
        {
            UseLocalTransports = true,
            AiDeployment = "test-deployment"
        };

        var result = new SantaClausOptionsValidator(configuration).Validate(Options.DefaultName, options);

        Assert.True(result.Succeeded, string.Join(" ", result.Failures ?? []));
    }

    [Fact]
    public void SantaClaus_rejects_live_resource_coordinates_in_local_mode()
    {
        var configuration = Configuration(("ConnectionStrings:SqlServer", "Server=(local);Database=test;"));
        var options = new SantaClausOptions
        {
            UseLocalTransports = true,
            EventHubsNamespace = "events.servicebus.windows.net",
            AiDeployment = "test-deployment"
        };

        var result = new SantaClausOptionsValidator(configuration).Validate(Options.DefaultName, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("Local transports", StringComparison.Ordinal));
    }

    [Fact]
    public void SantaClaus_rejects_invalid_retry_budget_and_message_content_capture()
    {
        var configuration = Configuration(
            ("ConnectionStrings:SqlServer", "Server=(local);Database=test;"),
            ("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "true"));
        var options = new SantaClausOptions
        {
            UseLocalTransports = true,
            AiDeployment = "test-deployment"
        };
        options.Evaluation.Retry.MaxAttempts = 0;

        var result = new SantaClausOptionsValidator(configuration).Validate(Options.DefaultName, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("positive integers", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("must not be enabled", StringComparison.Ordinal));
    }

    [Fact]
    public void Muflone_service_bus_intake_requires_an_enabled_transport_connection_and_client_id()
    {
        var configuration = Configuration(
            ("ConnectionStrings:SqlServer", "Server=(local);Database=test;"),
            ("Muflone:ServiceBus:Enabled", "true"),
            ("Muflone:ServiceBus:ConnectionString", "Endpoint=sb://example.invalid/;"),
            ("Muflone:ServiceBus:ClientId", "santaclaus"),
            ("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "false"));
        var options = new SantaClausOptions
        {
            UseLocalTransports = true,
            AiDeployment = "test-deployment",
            Intake = new() { Transport = "MufloneServiceBus" }
        };

        var result = new SantaClausOptionsValidator(configuration).Validate(Options.DefaultName, options);

        Assert.True(result.Succeeded, string.Join(" ", result.Failures ?? []));
    }

    [Fact]
    public void Muflone_service_bus_cannot_be_enabled_for_a_legacy_intake_route()
    {
        var configuration = Configuration(
            ("ConnectionStrings:SqlServer", "Server=(local);Database=test;"),
            ("Muflone:ServiceBus:Enabled", "true"));
        var options = new SantaClausOptions
        {
            UseLocalTransports = true,
            AiDeployment = "test-deployment"
        };

        var result = new SantaClausOptionsValidator(configuration).Validate(Options.DefaultName, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("only when", StringComparison.Ordinal));
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(value => value.Key, value => (string?)value.Value))
            .Build();
}
