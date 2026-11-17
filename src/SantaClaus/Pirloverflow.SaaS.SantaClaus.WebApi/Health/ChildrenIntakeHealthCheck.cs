using Microsoft.Extensions.Diagnostics.HealthChecks;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Health;

public sealed class ChildrenIntakeHealthCheck(ChildrenLetterReceiver receiver) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var result = receiver.IsReady
            ? HealthCheckResult.Healthy("Santa intake processor owns at least one active partition.")
            : HealthCheckResult.Unhealthy("Santa intake processor has no active partition.");
        return Task.FromResult(result);
    }
}
