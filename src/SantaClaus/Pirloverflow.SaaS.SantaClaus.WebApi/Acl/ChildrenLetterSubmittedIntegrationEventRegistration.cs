using Muflone;
using Muflone.Persistence;
using Muflone.Transport.Azure;
using Muflone.Transport.Azure.Models;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

public static class ChildrenLetterSubmittedIntegrationEventRegistration
{
    public static IServiceCollection AddChildrenLetterSubmittedIntegrationEvent(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        if (!string.Equals(
                configuration["SantaClaus:Intake:Transport"],
                "MufloneServiceBus",
                StringComparison.Ordinal))
        {
            return services;
        }

        var serviceBus = configuration.GetSection("Muflone:ServiceBus");
        if (!serviceBus.GetValue<bool>("Enabled")
            || string.IsNullOrWhiteSpace(serviceBus["ConnectionString"])
            || string.IsNullOrWhiteSpace(serviceBus["ClientId"]))
        {
            throw new InvalidOperationException(
                "MufloneServiceBus intake requires Muflone:ServiceBus:Enabled, ConnectionString, and ClientId.");
        }

        services.AddMufloneTransportAzure(new AzureServiceBusConfiguration(
            serviceBus["ConnectionString"]!,
            string.Empty,
            serviceBus["ClientId"]!));
        services.AddSingleton<ISerializer, ChildrenMufloneEventSerializer>();
        services.AddIntegrationEventHandler<ChildrenLetterSubmittedIntegrationEventHandler>();
        return services;
    }
}
