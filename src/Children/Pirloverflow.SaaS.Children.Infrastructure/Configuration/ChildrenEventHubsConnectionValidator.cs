using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configuration;

public sealed class ChildrenEventHubsConnectionValidator(IConfiguration configuration)
    : IValidateOptions<ChildrenOptions>
{
    public ValidateOptionsResult Validate(string? name, ChildrenOptions options)
    {
        var connectionString = configuration.GetConnectionString("children-letters");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return ValidateOptionsResult.Fail("ConnectionStrings:children-letters is required.");
        }

        var endpointSetting = connectionString
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(part => part.StartsWith("Endpoint=", StringComparison.OrdinalIgnoreCase));
        if (endpointSetting is null
            || !Uri.TryCreate(endpointSetting["Endpoint=".Length..], UriKind.Absolute, out var producerEndpoint))
        {
            return ValidateOptionsResult.Fail(
                "ConnectionStrings:children-letters must contain an Event Hubs Endpoint.");
        }

        if (options.UseLocalTransports == false
            && !string.Equals(
                producerEndpoint.Host,
                options.EventHubsNamespace,
                StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail(
                "Children:EventHubsNamespace must match the configured producer connection target.");
        }

        return ValidateOptionsResult.Success;
    }
}
