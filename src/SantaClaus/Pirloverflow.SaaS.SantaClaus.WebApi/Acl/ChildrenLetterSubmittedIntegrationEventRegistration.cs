using Muflone;
using Muflone.Persistence;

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

        services.AddSingleton<ISerializer, ChildrenMufloneEventSerializer>();
        services.AddIntegrationEventHandler<ChildrenLetterSubmittedIntegrationEventHandler>();

        return services;
    }
}
