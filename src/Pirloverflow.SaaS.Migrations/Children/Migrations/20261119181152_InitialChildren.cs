using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.Children.Migrations;

/// <inheritdoc />
public partial class _20261119181152_InitialChildren : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "dbo");

        migrationBuilder.CreateTable(
            name: "ChildrenLetters",
            schema: "dbo",
            columns: table => new
            {
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ChildName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ChildEmail = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OriginalText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AggregateVersion = table.Column<int>(type: "int", nullable: false, defaultValue: 1)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenLetters", x => x.LetterId);
            });

        migrationBuilder.CreateTable(
            name: "ChildrenSubmissionRequests",
            schema: "dbo",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenSubmissionRequests", x => x.RequestId);
                table.ForeignKey(
                    name: "FK_ChildrenSubmissionRequests_ChildrenLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenLetters",
                    principalColumn: "LetterId");
            });

        migrationBuilder.CreateTable(
            name: "ChildrenIntegrationEvents",
            schema: "dbo",
            columns: table => new
            {
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, defaultValue: "children.letter-submitted.v1"),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                PayloadUtf8 = table.Column<byte[]>(type: "varbinary(max)", maxLength: 131072, nullable: false),
                TraceParent = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                TraceState = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenIntegrationEvents", x => x.EventId);
                table.ForeignKey(
                    name: "FK_ChildrenIntegrationEvents_ChildrenLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenLetters",
                    principalColumn: "LetterId");
                table.ForeignKey(
                    name: "FK_ChildrenIntegrationEvents_ChildrenSubmissionRequests_RequestId",
                    column: x => x.RequestId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenSubmissionRequests",
                    principalColumn: "RequestId");
            });

        migrationBuilder.CreateTable(
            name: "ChildrenOutboxDeliveries",
            schema: "dbo",
            columns: table => new
            {
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                State = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, defaultValue: "Pending"),
                AttemptCount = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LeaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LastErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenOutboxDeliveries", x => x.EventId);
                table.ForeignKey(
                    name: "FK_ChildrenOutboxDeliveries_ChildrenIntegrationEvents_EventId",
                    column: x => x.EventId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenIntegrationEvents",
                    principalColumn: "EventId");
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenIntegrationEvents_LetterId",
            schema: "dbo",
            table: "ChildrenIntegrationEvents",
            column: "LetterId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenIntegrationEvents_RequestId",
            schema: "dbo",
            table: "ChildrenIntegrationEvents",
            column: "RequestId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenOutboxDeliveries_State_NextAttemptAtUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            columns: new[] { "State", "NextAttemptAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenSubmissionRequests_LetterId",
            schema: "dbo",
            table: "ChildrenSubmissionRequests",
            column: "LetterId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ChildrenOutboxDeliveries",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenIntegrationEvents",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenSubmissionRequests",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenLetters",
            schema: "dbo");
    }
}
