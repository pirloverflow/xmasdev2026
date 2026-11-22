using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Pirloverflow.SaaS.Migrations.Children;

public sealed class CesMigrationConnectionInterceptor(
    string? masterKeyPassword,
    string? eventHubNamespace) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        SetSessionContext(connection);
        base.ConnectionOpened(connection, eventData);
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await SetSessionContextAsync(connection, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private void SetSessionContext(DbConnection connection)
    {
        var (password, destination) = GetConfiguration();
        using var command = CreateCommand(connection, password, destination);
        command.ExecuteNonQuery();
    }

    private async Task SetSessionContextAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        var (password, destination) = GetConfiguration();
        await using var command = CreateCommand(connection, password, destination);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateCommand(DbConnection connection, string? password, string destination)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            EXEC sys.sp_set_session_context @key=N'ChildrenCesMasterKeyPassword', @value=@masterKeyPassword;
            EXEC sys.sp_set_session_context @key=N'ChildrenCesEventHubDestination', @value=@eventHubDestination;
            """;

        var passwordParameter = command.CreateParameter();
        passwordParameter.ParameterName = "@masterKeyPassword";
        passwordParameter.DbType = DbType.String;
        passwordParameter.Size = 128;
        passwordParameter.Value = (object?)password ?? DBNull.Value;
        command.Parameters.Add(passwordParameter);

        var destinationParameter = command.CreateParameter();
        destinationParameter.ParameterName = "@eventHubDestination";
        destinationParameter.DbType = DbType.String;
        destinationParameter.Size = 512;
        destinationParameter.Value = destination;
        command.Parameters.Add(destinationParameter);

        return command;
    }

    private (string? Password, string Destination) GetConfiguration()
    {
        var password = string.IsNullOrWhiteSpace(masterKeyPassword) ? null : masterKeyPassword;
        if (password is { Length: > 128 })
        {
            throw new InvalidOperationException(
                "CES_MASTER_KEY_PASSWORD must not exceed 128 characters.");
        }

        if (string.IsNullOrWhiteSpace(eventHubNamespace)
            || eventHubNamespace.Length > 247
            || eventHubNamespace.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character != '-'))
        {
            throw new InvalidOperationException(
                "CES_EVENT_HUB_NAMESPACE must contain a valid Event Hubs namespace name.");
        }

        return (
            password,
            $"{eventHubNamespace}.servicebus.windows.net:9093/children-letter-submitted-v1");
    }
}
