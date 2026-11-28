using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.Children.Migrations;

/// <inheritdoc />
public partial class _20261128151408_ChildrenLetterEventStoreAndAnalysisJobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ChildrenDomainEvents",
            schema: "dbo",
            columns: table => new
            {
                DomainEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StreamVersion = table.Column<int>(type: "int", nullable: false),
                EventType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SchemaVersion = table.Column<int>(type: "int", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TraceParent = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                TraceState = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenDomainEvents", x => x.DomainEventId);
                table.CheckConstraint("CK_ChildrenDomainEvents_EventType", "[EventType] = 'children.letter-registered.v1'");
                table.CheckConstraint("CK_ChildrenDomainEvents_Identifiers", "[DomainEventId] <> '00000000-0000-0000-0000-000000000000' AND [LetterId] <> '00000000-0000-0000-0000-000000000000' AND [RequestId] <> '00000000-0000-0000-0000-000000000000'");
                table.CheckConstraint("CK_ChildrenDomainEvents_SchemaVersion", "[SchemaVersion] = 1");
                table.CheckConstraint("CK_ChildrenDomainEvents_StreamVersion", "[StreamVersion] > 0");
                table.ForeignKey(
                    name: "FK_ChildrenDomainEvents_ChildrenLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenLetters",
                    principalColumn: "LetterId");
                table.ForeignKey(
                    name: "FK_ChildrenDomainEvents_ChildrenSubmissionRequests_RequestId",
                    column: x => x.RequestId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenSubmissionRequests",
                    principalColumn: "RequestId");
            });

        migrationBuilder.CreateTable(
            name: "ChildrenLetterAnalysisJobs",
            schema: "dbo",
            columns: table => new
            {
                DomainEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlannedIntegrationEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                AnalysisRevision = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                AttemptCount = table.Column<int>(type: "int", nullable: false),
                NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LeaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                LastErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                DiscardReason = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChildrenLetterAnalysisJobs", x => x.DomainEventId);
                table.CheckConstraint("CK_ChildrenLetterAnalysisJobs_AttemptCount", "[AttemptCount] >= 0");
                table.CheckConstraint("CK_ChildrenLetterAnalysisJobs_DiscardReason", "([State] = 'Discarded' AND [DiscardReason] = 'no_explicit_wishes') OR ([State] <> 'Discarded' AND [DiscardReason] IS NULL)");
                table.CheckConstraint("CK_ChildrenLetterAnalysisJobs_Identifiers", "[DomainEventId] <> '00000000-0000-0000-0000-000000000000' AND [LetterId] <> '00000000-0000-0000-0000-000000000000' AND [PlannedIntegrationEventId] <> '00000000-0000-0000-0000-000000000000'");
                table.CheckConstraint("CK_ChildrenLetterAnalysisJobs_Lease", "([State] = 'Leased' AND [LeaseId] IS NOT NULL AND [LeaseUntilUtc] IS NOT NULL) OR ([State] <> 'Leased' AND [LeaseId] IS NULL AND [LeaseUntilUtc] IS NULL)");
                table.CheckConstraint("CK_ChildrenLetterAnalysisJobs_RetryAt", "([State] = 'RetryWaiting' AND [NextAttemptAtUtc] IS NOT NULL) OR ([State] <> 'RetryWaiting' AND [NextAttemptAtUtc] IS NULL)");
                table.CheckConstraint("CK_ChildrenLetterAnalysisJobs_State", "[State] IN ('Pending', 'Leased', 'RetryWaiting', 'Blocked', 'Completed', 'Discarded')");
                table.CheckConstraint("CK_ChildrenLetterAnalysisJobs_Terminal", "([State] IN ('Completed', 'Discarded') AND [CompletedAtUtc] IS NOT NULL) OR ([State] NOT IN ('Completed', 'Discarded') AND [CompletedAtUtc] IS NULL)");
                table.ForeignKey(
                    name: "FK_ChildrenLetterAnalysisJobs_ChildrenDomainEvents_DomainEventId",
                    column: x => x.DomainEventId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenDomainEvents",
                    principalColumn: "DomainEventId");
                table.ForeignKey(
                    name: "FK_ChildrenLetterAnalysisJobs_ChildrenLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "ChildrenLetters",
                    principalColumn: "LetterId");
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenDomainEvents_LetterId_StreamVersion",
            schema: "dbo",
            table: "ChildrenDomainEvents",
            columns: new[] { "LetterId", "StreamVersion" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenDomainEvents_RequestId",
            schema: "dbo",
            table: "ChildrenDomainEvents",
            column: "RequestId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenLetterAnalysisJobs_LetterId",
            schema: "dbo",
            table: "ChildrenLetterAnalysisJobs",
            column: "LetterId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenLetterAnalysisJobs_PlannedIntegrationEventId",
            schema: "dbo",
            table: "ChildrenLetterAnalysisJobs",
            column: "PlannedIntegrationEventId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChildrenLetterAnalysisJobs_State_NextAttemptAtUtc_LeaseUntilUtc",
            schema: "dbo",
            table: "ChildrenLetterAnalysisJobs",
            columns: new[] { "State", "NextAttemptAtUtc", "LeaseUntilUtc" });

    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ChildrenLetterAnalysisJobs",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "ChildrenDomainEvents",
            schema: "dbo");
    }
}
