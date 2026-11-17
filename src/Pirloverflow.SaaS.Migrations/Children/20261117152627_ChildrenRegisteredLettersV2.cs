using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.Children;

/// <inheritdoc />
public partial class _20261117152627_ChildrenRegisteredLettersV2 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "dbo",
            table: "ChildrenSubmissionRequests",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<string>(
            name: "RequestBodyHash",
            schema: "dbo",
            table: "ChildrenSubmissionRequests",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTimeOffset>(
            name: "NextAttemptAtUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "datetimeoffset",
            nullable: true,
            oldClrType: typeof(DateTimeOffset),
            oldType: "datetimeoffset");

        migrationBuilder.AddColumn<Guid>(
            name: "ActiveAttemptId",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ActiveAttemptStartedAtUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "AttemptNumber",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "CycleAttemptCount",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CycleDeadlineUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CycleStartedAtUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FailureClass",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FailureConfigurationRevision",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "nvarchar(128)",
            maxLength: 128,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "RetryCycle",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<string>(
            name: "RetryPolicySnapshot",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ChildReference",
            schema: "dbo",
            table: "ChildrenLetters",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "RegistrationVersion",
            schema: "dbo",
            table: "ChildrenLetters",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "SeasonYear",
            schema: "dbo",
            table: "ChildrenLetters",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ChildrenOutboxAttempts",
            schema: "dbo",
            columns: table => new
            {
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AttemptNumber = table.Column<int>(type: "int", nullable: false),
                RetryCycle = table.Column<int>(type: "int", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Outcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                FailureClass = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                SafeFailureCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                ConfigurationRevision = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenOutboxAttempts", x => x.AttemptId);
                table.ForeignKey(
                    name: "FK_ChildrenOutboxAttempts_ChildrenIntegrationEvents_EventId",
                    column: x => x.EventId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenIntegrationEvents",
                    principalColumn: "EventId");
            });

        migrationBuilder.CreateTable(
            name: "ChildrenRegisteredWishes",
            schema: "dbo",
            columns: table => new
            {
                WishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Ordinal = table.Column<int>(type: "int", nullable: false),
                OriginalText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OriginalQuantityText = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenRegisteredWishes", x => x.WishId);
                table.CheckConstraint("CK_ChildrenRegisteredWishes_Ordinal", "[Ordinal] >= 1");
                table.ForeignKey(
                    name: "FK_ChildrenRegisteredWishes_ChildrenLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenLetters",
                    principalColumn: "LetterId");
            });

        migrationBuilder.CreateTable(
            name: "ChildrenReplayRequests",
            schema: "dbo",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ProducerNamespace = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: false),
                EventHubName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                FromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CapturedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenReplayRequests", x => x.RequestId);
            });

        migrationBuilder.CreateTable(
            name: "ChildrenReplayItems",
            schema: "dbo",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AssignedRetryCycle = table.Column<int>(type: "int", nullable: true),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                LastSafeErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenReplayItems", x => new { x.RequestId, x.EventId });
                table.CheckConstraint("CK_ChildrenReplayItems_AssignedCycle", "([AssignedRetryCycle] IS NULL OR [AssignedRetryCycle] > 0) AND ([State] NOT IN ('Queued', 'Succeeded') OR [AssignedRetryCycle] IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_ChildrenReplayItems_ChildrenIntegrationEvents_EventId",
                    column: x => x.EventId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenIntegrationEvents",
                    principalColumn: "EventId");
                table.ForeignKey(
                    name: "FK_ChildrenReplayItems_ChildrenReplayRequests_RequestId",
                    column: x => x.RequestId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenReplayRequests",
                    principalColumn: "RequestId");
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenOutboxAttempts_EventId_AttemptNumber",
            schema: "dbo",
            table: "ChildrenOutboxAttempts",
            columns: new[] { "EventId", "AttemptNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenRegisteredWishes_LetterId_Ordinal",
            schema: "dbo",
            table: "ChildrenRegisteredWishes",
            columns: new[] { "LetterId", "Ordinal" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenReplayItems_EventId_AssignedRetryCycle",
            schema: "dbo",
            table: "ChildrenReplayItems",
            columns: new[] { "EventId", "AssignedRetryCycle" });

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenReplayItems_RequestId_State",
            schema: "dbo",
            table: "ChildrenReplayItems",
            columns: new[] { "RequestId", "State" });

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenReplayRequests_ActiveTarget",
            schema: "dbo",
            table: "ChildrenReplayRequests",
            columns: new[] { "ProducerNamespace", "EventHubName", "State" },
            unique: true,
            filter: "[State] IN ('Pending', 'Running')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ChildrenOutboxAttempts",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenRegisteredWishes",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenReplayItems",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenReplayRequests",
            schema: "dbo");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "dbo",
            table: "ChildrenSubmissionRequests");

        migrationBuilder.DropColumn(
            name: "RequestBodyHash",
            schema: "dbo",
            table: "ChildrenSubmissionRequests");

        migrationBuilder.DropColumn(
            name: "ActiveAttemptId",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "ActiveAttemptStartedAtUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "AttemptNumber",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "CycleAttemptCount",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "CycleDeadlineUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "CycleStartedAtUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "FailureClass",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "FailureConfigurationRevision",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "RetryCycle",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "RetryPolicySnapshot",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries");

        migrationBuilder.DropColumn(
            name: "ChildReference",
            schema: "dbo",
            table: "ChildrenLetters");

        migrationBuilder.DropColumn(
            name: "RegistrationVersion",
            schema: "dbo",
            table: "ChildrenLetters");

        migrationBuilder.DropColumn(
            name: "SeasonYear",
            schema: "dbo",
            table: "ChildrenLetters");

        migrationBuilder.AlterColumn<DateTimeOffset>(
            name: "NextAttemptAtUtc",
            schema: "dbo",
            table: "ChildrenOutboxDeliveries",
            type: "datetimeoffset",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
            oldClrType: typeof(DateTimeOffset),
            oldType: "datetimeoffset",
            oldNullable: true);
    }
}
