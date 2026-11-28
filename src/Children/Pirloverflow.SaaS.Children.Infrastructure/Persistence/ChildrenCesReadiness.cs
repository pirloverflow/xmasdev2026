using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class ChildrenCesReadiness(IConfiguration configuration)
{
    public async Task<bool> IsReadyAsync(
        ChildrenDbContext context,
        CancellationToken cancellationToken)
    {
        var eventHubNamespace = configuration["CES_EVENT_HUB_NAMESPACE"];
        if (string.IsNullOrWhiteSpace(eventHubNamespace)
            || eventHubNamespace.Length > 247
            || eventHubNamespace.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character != '-'))
        {
            return false;
        }

        var destination = new SqlParameter("@ExpectedDestination", SqlDbType.NVarChar, 512)
        {
            Value = $"{eventHubNamespace}.servicebus.windows.net:9093/children-letter-submitted-v1"
        };
        var results = await context.Database.SqlQueryRaw<bool>(
                "EXEC dbo.ChildrenCesReadiness @ExpectedDestination WITH RESULT SETS ((Value bit))",
                destination)
            .ToListAsync(cancellationToken);
        return results.Count == 1 && results[0];
    }
}
