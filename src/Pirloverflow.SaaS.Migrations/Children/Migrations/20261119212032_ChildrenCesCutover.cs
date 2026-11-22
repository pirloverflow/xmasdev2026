using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.Children.Migrations;

/// <inheritdoc />
public partial class _20261119212032_ChildrenCesCutover : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF EXISTS (
                SELECT 1
                FROM [dbo].[ChildrenIntegrationEvents] AS events
                LEFT JOIN [dbo].[ChildrenOutboxDeliveries] AS deliveries
                    ON deliveries.[EventId] = events.[EventId]
                WHERE events.[EventType] = N'children.letter-submitted.v1'
                    AND (deliveries.[EventId] IS NULL
                        OR deliveries.[State] NOT IN (N'Published', N'Sent')
                        OR deliveries.[PublishedAtUtc] IS NULL))
            BEGIN
                THROW 51000, 'CES cutover blocked: legacy deliveries require an approved backfill.', 1;
            END;

            ALTER TABLE [dbo].[ChildrenIntegrationEvents]
                ADD [PayloadJson] nvarchar(max) NULL;

            UPDATE [dbo].[ChildrenIntegrationEvents]
            SET [PayloadJson] = CONVERT(
                nvarchar(max),
                CONVERT(varchar(max), [PayloadUtf8]) COLLATE Latin1_General_100_BIN2_UTF8);

            IF EXISTS (
                SELECT 1
                FROM [dbo].[ChildrenIntegrationEvents]
                WHERE [PayloadJson] IS NULL
                    OR ISJSON([PayloadJson]) <> 1
                    OR CONVERT(
                        varbinary(max),
                        CONVERT(varchar(max), [PayloadJson] COLLATE Latin1_General_100_BIN2_UTF8))
                        <> [PayloadUtf8])
            BEGIN
                THROW 51001, 'CES cutover blocked: a legacy event payload failed JSON or UTF-8 round-trip validation.', 1;
            END;

            ALTER TABLE [dbo].[ChildrenIntegrationEvents]
                ALTER COLUMN [PayloadJson] nvarchar(max) NOT NULL;

            ALTER TABLE [dbo].[ChildrenIntegrationEvents]
                DROP COLUMN [PayloadUtf8];

            DELETE deliveries
            FROM [dbo].[ChildrenOutboxDeliveries] AS deliveries
            JOIN [dbo].[ChildrenIntegrationEvents] AS events
                ON events.[EventId] = deliveries.[EventId]
            WHERE events.[EventType] = N'children.letter-submitted.v1';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "THROW 51002, 'CES cutover cannot be downgraded because legacy delivery state is not recoverable.', 1;");
    }
}
