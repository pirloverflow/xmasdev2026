using Microsoft.Extensions.Diagnostics.HealthChecks;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Health;

public sealed class ChildrenIntakeHealthCheck(IChildrenIntakeStatus receiver) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var result = receiver.IsReady
            ? HealthCheckResult.Healthy("Santa intake processor is running.")
            : HealthCheckResult.Unhealthy("Santa intake processor is not ready.");
        return Task.FromResult(result);
    }
}
