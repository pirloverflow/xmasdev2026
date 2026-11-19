using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Pirloverflow.SaaS.Children.Infrastructure;

namespace Pirloverflow.SaaS.Children.WebApi.Health;

public sealed class ChildrenDatabaseHealthCheck(IDbContextFactory<ChildrenDbContext> contextFactory)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        _ = await dbContext.Letters.AnyAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
