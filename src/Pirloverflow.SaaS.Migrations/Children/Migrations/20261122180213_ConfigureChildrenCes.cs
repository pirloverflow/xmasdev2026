using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.Children.Migrations;

/// <inheritdoc />
public partial class _20261122180213_ConfigureChildrenCes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DECLARE @masterKeyPassword nvarchar(128) =
                TRY_CONVERT(nvarchar(128), SESSION_CONTEXT(N'ChildrenCesMasterKeyPassword'));
            DECLARE @eventHubDestination nvarchar(512) =
                TRY_CONVERT(nvarchar(512), SESSION_CONTEXT(N'ChildrenCesEventHubDestination'));

            IF @eventHubDestination IS NULL
                THROW 51010, 'CES configuration is missing its external Event Hubs destination.', 1;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.databases
                WHERE database_id = DB_ID()
                  AND recovery_model_desc = N'FULL')
                THROW 51011, 'CES requires the database to use the FULL recovery model.', 1;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.symmetric_keys
                WHERE name = N'##MS_DatabaseMasterKey##')
            BEGIN
                IF @masterKeyPassword IS NULL
                    THROW 51012, 'CES requires an externally supplied master-key password.', 1;

                DECLARE @createMasterKeySql nvarchar(max) =
                    N'CREATE MASTER KEY ENCRYPTION BY PASSWORD = N'''
                    + REPLACE(@masterKeyPassword, N'''', N'''''')
                    + N'''';
                EXEC sys.sp_executesql @createMasterKeySql;
            END;

            IF EXISTS (
                SELECT 1
                FROM sys.database_scoped_credentials
                WHERE name = N'ChildrenCesManagedIdentity'
                  AND credential_identity <> N'Managed Identity')
                THROW 51013, 'The CES credential exists with an unexpected identity.', 1;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.database_scoped_credentials
                WHERE name = N'ChildrenCesManagedIdentity')
            BEGIN
                CREATE DATABASE SCOPED CREDENTIAL [ChildrenCesManagedIdentity]
                    WITH IDENTITY = N'Managed Identity';
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.databases
                WHERE database_id = DB_ID()
                  AND is_event_stream_enabled = 1)
                EXEC sys.sp_enable_event_stream;

            DECLARE @isReplicated bit =
                COALESCE((
                    SELECT is_replicated
                    FROM sys.tables
                    WHERE object_id = OBJECT_ID(N'dbo.ChildrenIntegrationEvents')
                ), 0);

            IF @isReplicated = 0
            BEGIN
                EXEC sys.sp_create_event_stream_group
                    @stream_group_name = N'children-letter-submitted-v1',
                    @destination_type = N'AzureEventHubs',
                    @destination_location = @eventHubDestination,
                    @destination_credential = N'ChildrenCesManagedIdentity',
                    @max_message_size_kb = 256,
                    @partition_key_scheme = N'Table',
                    @encoding = N'JSON';

                EXEC sys.sp_add_object_to_event_stream_group
                    @stream_group_name = N'children-letter-submitted-v1',
                    @object_name = N'dbo.ChildrenIntegrationEvents',
                    @include_all_columns = 1,
                    @include_old_values = 0,
                    @include_old_lob_values = 0;
            END;

            DECLARE @streamedTables TABLE
            (
                table_group_id uniqueidentifier NOT NULL,
                table_group_name nvarchar(140) NOT NULL,
                schema_name sysname NOT NULL,
                table_name sysname NOT NULL,
                table_id uniqueidentifier NOT NULL,
                destination_location nvarchar(512) NULL,
                workspace_id nvarchar(247) NULL,
                state tinyint NOT NULL,
                table_object_id int NOT NULL
            );

            INSERT INTO @streamedTables
            EXEC sys.sp_help_change_feed_table;

            IF (SELECT COUNT(*)
                FROM @streamedTables
                WHERE table_group_name = N'children-letter-submitted-v1') <> 1
                OR NOT EXISTS (
                    SELECT 1
                    FROM @streamedTables
                    WHERE table_group_name = N'children-letter-submitted-v1'
                      AND schema_name = N'dbo'
                      AND table_name = N'ChildrenIntegrationEvents'
                      AND destination_location = @eventHubDestination
                      AND state IN (1, 2, 3, 4))
                THROW 51014, 'CES stream-group membership or destination does not match the approved configuration.', 1;

            IF EXISTS (
                SELECT 1
                FROM sys.tables
                WHERE is_replicated = 1
                  AND object_id <> OBJECT_ID(N'dbo.ChildrenIntegrationEvents'))
                THROW 51015, 'CES must stream only dbo.ChildrenIntegrationEvents in this database.', 1;
            """);

        migrationBuilder.Sql(
            """
            CREATE OR ALTER PROCEDURE dbo.ChildrenCesReadiness
                @ExpectedDestination nvarchar(512)
            WITH EXECUTE AS OWNER
            AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (
                    SELECT 1
                    FROM sys.databases
                    WHERE database_id = DB_ID()
                      AND recovery_model_desc = N'FULL'
                      AND is_event_stream_enabled = 1)
                    OR NOT EXISTS (
                        SELECT 1
                        FROM sys.symmetric_keys
                        WHERE name = N'##MS_DatabaseMasterKey##')
                    OR NOT EXISTS (
                        SELECT 1
                        FROM sys.database_scoped_credentials
                        WHERE name = N'ChildrenCesManagedIdentity'
                          AND credential_identity = N'Managed Identity')
                    OR NOT EXISTS (
                        SELECT 1
                        FROM sys.tables
                        WHERE object_id = OBJECT_ID(N'dbo.ChildrenIntegrationEvents')
                          AND is_replicated = 1)
                BEGIN
                    SELECT CONVERT(bit, 0);
                    RETURN;
                END;

                DECLARE @streamedTables TABLE
                (
                    table_group_id uniqueidentifier NOT NULL,
                    table_group_name nvarchar(140) NOT NULL,
                    schema_name sysname NOT NULL,
                    table_name sysname NOT NULL,
                    table_id uniqueidentifier NOT NULL,
                    destination_location nvarchar(512) NULL,
                    workspace_id nvarchar(247) NULL,
                    state tinyint NOT NULL,
                    table_object_id int NOT NULL
                );

                INSERT INTO @streamedTables
                EXEC sys.sp_help_change_feed_table;

                IF (SELECT COUNT(*)
                    FROM @streamedTables
                    WHERE table_group_name = N'children-letter-submitted-v1') <> 1
                    OR NOT EXISTS (
                        SELECT 1
                        FROM @streamedTables
                        WHERE table_group_name = N'children-letter-submitted-v1'
                          AND schema_name = N'dbo'
                          AND table_name = N'ChildrenIntegrationEvents'
                          AND destination_location = @ExpectedDestination
                          AND state = 4)
                BEGIN
                    SELECT CONVERT(bit, 0);
                    RETURN;
                END;

                SELECT CONVERT(bit, 1);
            END;
            """,
            suppressTransaction: true);

        migrationBuilder.Sql("GRANT EXECUTE ON OBJECT::dbo.ChildrenCesReadiness TO public;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "THROW 51016, 'CES configuration is external state and cannot be safely reverted by an EF migration.', 1;");
    }
}
