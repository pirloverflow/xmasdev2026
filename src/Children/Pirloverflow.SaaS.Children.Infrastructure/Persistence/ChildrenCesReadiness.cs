using System.Data;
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

        await context.Database.OpenConnectionAsync(cancellationToken);
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "EXEC dbo.ChildrenCesReadiness @ExpectedDestination";
        var destination = command.CreateParameter();
        destination.ParameterName = "@ExpectedDestination";
        destination.DbType = DbType.String;
        destination.Size = 512;
        destination.Value =
            $"{eventHubNamespace}.servicebus.windows.net:9093/children-letter-submitted-v1";
        command.Parameters.Add(destination);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is true;
    }
}
