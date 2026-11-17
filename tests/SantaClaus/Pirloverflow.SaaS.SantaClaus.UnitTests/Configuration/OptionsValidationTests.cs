using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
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
    public void Children_requires_complete_UTC_replay_configuration()
    {
        var configuration = Configuration(("ConnectionStrings:SqlServer", "Server=(local);Database=test;"));
        var options = new ChildrenOptions
        {
            UseLocalTransports = true,
            ReplayRequestId = Guid.NewGuid().ToString(),
            ReplayFromUtc = "2026-11-17T12:00:00Z",
            ReplayReason = "operator recovery"
        };

        var result = new ChildrenOptionsValidator(configuration).Validate(Options.DefaultName, options);
        Assert.True(result.Succeeded, string.Join(" ", result.Failures ?? []));

        options.ReplayFromUtc = "2026-11-17T12:00:00";
        result = new ChildrenOptionsValidator(configuration).Validate(Options.DefaultName, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("must be a UTC instant", StringComparison.Ordinal));
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(value => value.Key, value => (string?)value.Value))
            .Build();
}
