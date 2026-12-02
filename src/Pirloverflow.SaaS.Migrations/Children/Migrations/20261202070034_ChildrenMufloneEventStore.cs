using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.Children.Migrations;

/// <inheritdoc />
public partial class _20261202070034_ChildrenMufloneEventStore : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ChildrenEventStore",
            schema: "dbo",
            columns: table => new
            {
                MessageId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                AggregateId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                AggregateName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                AggregateType = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                EventType = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                Metadata = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                CommitPosition = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DomainEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, computedColumnSql: "TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId'))", stored: true),
                RegistrationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, computedColumnSql: "TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId'))", stored: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenEventStore", x => x.MessageId);
                table.CheckConstraint("CK_ChildrenEventStore_LogicalIdentifiers", "[AggregateName] <> N'letter' OR (JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId') IS NOT NULL AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId')) IS NOT NULL AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId')) <> '00000000-0000-0000-0000-000000000000' AND ([Version] <> 1 OR (JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId') IS NOT NULL AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId')) IS NOT NULL AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId')) <> '00000000-0000-0000-0000-000000000000')))");
                table.CheckConstraint("CK_ChildrenEventStore_Version", "[Version] > 0");
            });

        migrationBuilder.CreateTable(
            name: "ChildrenEventStorePosition",
            schema: "dbo",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CommitPosition = table.Column<long>(type: "bigint", nullable: false),
                PreparePosition = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenEventStorePosition", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenEventStore_CommitPosition",
            schema: "dbo",
            table: "ChildrenEventStore",
            column: "CommitPosition");

        migrationBuilder.CreateIndex(
            name: "UX_ChildrenEventStore_AggregateVersion",
            schema: "dbo",
            table: "ChildrenEventStore",
            columns: new[] { "AggregateName", "AggregateId", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_ChildrenEventStore_DomainEventId",
            schema: "dbo",
            table: "ChildrenEventStore",
            column: "DomainEventId",
            unique: true,
            filter: "[AggregateName] = N'letter'");

        migrationBuilder.CreateIndex(
            name: "UX_ChildrenEventStore_RegistrationRequestId",
            schema: "dbo",
            table: "ChildrenEventStore",
            column: "RegistrationRequestId",
            unique: true,
            filter: "[AggregateName] = N'letter' AND [Version] = 1");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ChildrenEventStore",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenEventStorePosition",
            schema: "dbo");
    }
}
