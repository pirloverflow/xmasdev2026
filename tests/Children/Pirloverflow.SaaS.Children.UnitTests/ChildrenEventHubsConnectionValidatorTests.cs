using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.UnitTests;

public sealed class ChildrenEventHubsConnectionValidatorTests
{
    [Fact]
    public void Live_startup_requires_a_producer_connection_matching_the_configured_namespace()
    {
        var options = new ChildrenOptions
        {
            UseLocalTransports = false,
            EventHubsNamespace = "children.servicebus.windows.net"
        };

        var missing = new ChildrenEventHubsConnectionValidator(Configuration(null))
            .Validate(Options.DefaultName, options);
        Assert.False(missing.Succeeded);
        Assert.Contains(missing.Failures!, failure => failure.Contains("is required", StringComparison.Ordinal));

        var matching = new ChildrenEventHubsConnectionValidator(Configuration(
                "Endpoint=sb://children.servicebus.windows.net/"))
            .Validate(Options.DefaultName, options);
        Assert.True(matching.Succeeded);

        var mismatch = new ChildrenEventHubsConnectionValidator(Configuration(
                "Endpoint=sb://other.servicebus.windows.net/"))
            .Validate(Options.DefaultName, options);
        Assert.False(mismatch.Succeeded);
        Assert.Contains(mismatch.Failures!, failure => failure.Contains("must match", StringComparison.Ordinal));
    }

    private static IConfiguration Configuration(string? producerConnectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:children-letters"] = producerConnectionString
            })
            .Build();
}
