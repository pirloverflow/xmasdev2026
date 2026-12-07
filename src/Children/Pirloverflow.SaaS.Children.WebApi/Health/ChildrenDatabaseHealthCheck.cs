using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Muflone.Persistence.Sql;

namespace Pirloverflow.SaaS.Children.WebApi.Health;

public sealed class ChildrenDatabaseHealthCheck(EventStoreContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The Children database is unavailable.");
    }
}
