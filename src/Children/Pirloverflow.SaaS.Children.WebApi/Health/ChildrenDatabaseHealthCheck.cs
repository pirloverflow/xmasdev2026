using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.WebApi.Health;

public sealed class ChildrenDatabaseHealthCheck(
    IDbContextFactory<ChildrenDbContext> contextFactory,
    ChildrenCesReadiness cesReadiness,
    LetterRegistrationRecoveryHealth recoveryHealth)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        _ = await dbContext.Letters.AnyAsync(cancellationToken);
        if (!await cesReadiness.IsReadyAsync(dbContext, cancellationToken))
        {
            return HealthCheckResult.Unhealthy("Children CES is not configured for the approved event stream.");
        }

        return recoveryHealth.IsDegraded
            ? new HealthCheckResult(HealthStatus.Degraded, "Children registration recovery is degraded.")
            : HealthCheckResult.Healthy();
    }
}
