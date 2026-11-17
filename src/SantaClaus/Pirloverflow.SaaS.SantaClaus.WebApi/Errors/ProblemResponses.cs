using Pirloverflow.SaaS.ServiceDefaults;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Errors;

public static class ProblemResponses
{
    public static IServiceCollection AddSantaProblemResponses(this IServiceCollection services)
    {
        return services.AddSafeExceptionHandling();
    }
}
