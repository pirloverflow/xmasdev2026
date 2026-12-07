using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.Children.Migrations;

/// <inheritdoc />
public partial class _20261207104352_ChildrenRegistrationOnly : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF EXISTS (
                SELECT 1
                FROM sys.tables
                WHERE object_id = OBJECT_ID(N'dbo.ChildrenIntegrationEvents')
                  AND is_replicated = 1)
            BEGIN
                DECLARE @removeObjectResult int;
                EXEC @removeObjectResult = sys.sp_remove_object_from_event_stream_group
                    @stream_group_name = N'children-letter-submitted-v1',
                    @object_name = N'dbo.ChildrenIntegrationEvents';
                IF @removeObjectResult <> 0
                    THROW 51017, 'The Children table could not be removed from its CES stream group.', 1;

                DECLARE @dropGroupResult int;
                EXEC @dropGroupResult = sys.sp_drop_event_stream_group
                    @stream_group_name = N'children-letter-submitted-v1';
                IF @dropGroupResult <> 0
                    THROW 51018, 'The Children CES stream group could not be removed.', 1;
            END;

            DROP PROCEDURE IF EXISTS dbo.ChildrenCesReadiness;
            """,
            suppressTransaction: true);

        migrationBuilder.DropTable(
            name: "ChildrenLetterAnalysisJobs",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenOutboxAttempts",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenOutboxDeliveries",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenRegisteredWishes",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenReplayItems",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenDomainEvents",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenIntegrationEvents",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenReplayRequests",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenSubmissionRequests",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenLetters",
            schema: "dbo");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "THROW 51019, 'Children publication cleanup is irreversible because data and external CES state were removed.', 1;");
    }
}
