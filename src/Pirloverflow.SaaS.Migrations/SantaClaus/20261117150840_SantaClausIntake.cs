using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pirloverflow.SaaS.Migrations.SantaClaus;

/// <inheritdoc />
public partial class _20261117150840_SantaClausIntake : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "dbo");

        migrationBuilder.CreateTable(
            name: "SantaClausInbox",
            schema: "dbo",
            columns: table => new
            {
                Source = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                PayloadHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Transport = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AppliedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Namespace = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: true),
                Entity = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                PartitionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                SequenceNumber = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausInbox", x => new { x.Source, x.EventId });
            });

        migrationBuilder.CreateTable(
            name: "SantaClausLetters",
            schema: "dbo",
            columns: table => new
            {
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ChildReference = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SeasonYear = table.Column<int>(type: "int", nullable: false),
                ChildName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ChildEmail = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OriginalText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Source = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                SourceEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SourceRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RegistrationHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                RegistrationVersion = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                InputRevision = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                AggregateVersion = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                CaseVersion = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                IntakeState = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                EvaluationState = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausLetters", x => x.LetterId);
                table.CheckConstraint("CK_SantaClausLetters_InputRevision", "[InputRevision] >= 1");
                table.CheckConstraint("CK_SantaClausLetters_RegistrationVersion", "[RegistrationVersion] >= 1");
                table.CheckConstraint("CK_SantaClausLetters_SeasonYear", "[SeasonYear] BETWEEN 1 AND 9999");
            });

        migrationBuilder.CreateTable(
            name: "SantaClausQuarantine",
            schema: "dbo",
            columns: table => new
            {
                QuarantineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Namespace = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: true),
                Entity = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                PartitionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                SequenceNumber = table.Column<long>(type: "bigint", nullable: true),
                OriginalBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PayloadHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                SafeErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                FirstSeenAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ResolutionHistoryJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausQuarantine", x => x.QuarantineId);
            });

        migrationBuilder.CreateTable(
            name: "SantaClausEvaluationJobs",
            schema: "dbo",
            columns: table => new
            {
                JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InputRevision = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                AttemptNumber = table.Column<int>(type: "int", nullable: false),
                NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LeaseToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LastSafeErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                RetryCycle = table.Column<int>(type: "int", nullable: false),
                CycleAttemptCount = table.Column<int>(type: "int", nullable: false),
                CycleStartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CycleDeadlineUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RetryPolicySnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                FailureClass = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                FailureConfigurationRevision = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausEvaluationJobs", x => x.JobId);
                table.CheckConstraint("CK_SantaClausEvaluationJobs_AttemptNumber", "[AttemptNumber] >= 0");
                table.CheckConstraint("CK_SantaClausEvaluationJobs_CycleAttemptCount", "[CycleAttemptCount] >= 0");
                table.CheckConstraint("CK_SantaClausEvaluationJobs_RetryCycle", "[RetryCycle] >= 1");
                table.ForeignKey(
                    name: "FK_SantaClausEvaluationJobs_SantaClausLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "SantaClausLetters",
                    principalColumn: "LetterId");
            });

        migrationBuilder.CreateTable(
            name: "SantaClausWishes",
            schema: "dbo",
            columns: table => new
            {
                WishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Ordinal = table.Column<int>(type: "int", nullable: false),
                OriginalText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OriginalQuantityText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ReviewState = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                DecisionState = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ActiveDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AcceptedEvaluationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                InterpretedGift = table.Column<string>(type: "nvarchar(max)", nullable: true),
                NormalizedQuantity = table.Column<int>(type: "int", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausWishes", x => x.WishId);
                table.CheckConstraint("CK_SantaClausWishes_Ordinal", "[Ordinal] >= 1");
                table.ForeignKey(
                    name: "FK_SantaClausWishes_SantaClausLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "SantaClausLetters",
                    principalColumn: "LetterId");
            });

        migrationBuilder.CreateTable(
            name: "SantaClausHistory",
            schema: "dbo",
            columns: table => new
            {
                HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WishId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OccurrenceType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                PriorOutcome = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                NewOutcome = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Authority = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CausationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SourceEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CommittedCaseVersion = table.Column<long>(type: "bigint", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausHistory", x => x.HistoryId);
                table.ForeignKey(
                    name: "FK_SantaClausHistory_SantaClausLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "SantaClausLetters",
                    principalColumn: "LetterId");
                table.ForeignKey(
                    name: "FK_SantaClausHistory_SantaClausWishes_WishId",
                    column: x => x.WishId,
                    principalSchema: "dbo",
                    principalTable: "SantaClausWishes",
                    principalColumn: "WishId");
            });

        migrationBuilder.CreateTable(
            name: "SantaClausOutbox",
            schema: "dbo",
            columns: table => new
            {
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LetterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WishId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BusinessCausationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EventType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Destination = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                BodyUtf8 = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                TraceParent = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                TraceState = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CommittedCaseVersion = table.Column<long>(type: "bigint", nullable: false),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                LeaseToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LastSafeErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                AttemptNumber = table.Column<int>(type: "int", nullable: false),
                RetryCycle = table.Column<int>(type: "int", nullable: false),
                CycleAttemptCount = table.Column<int>(type: "int", nullable: false),
                CycleStartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CycleDeadlineUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RetryPolicySnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                FailureClass = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                FailureConfigurationRevision = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausOutbox", x => x.EventId);
                table.ForeignKey(
                    name: "FK_SantaClausOutbox_SantaClausLetters_LetterId",
                    column: x => x.LetterId,
                    principalSchema: "dbo",
                    principalTable: "SantaClausLetters",
                    principalColumn: "LetterId");
                table.ForeignKey(
                    name: "FK_SantaClausOutbox_SantaClausWishes_WishId",
                    column: x => x.WishId,
                    principalSchema: "dbo",
                    principalTable: "SantaClausWishes",
                    principalColumn: "WishId");
            });

        migrationBuilder.CreateTable(
            name: "SantaClausDeliveryAttempts",
            schema: "dbo",
            columns: table => new
            {
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RetryCycle = table.Column<int>(type: "int", nullable: false),
                AttemptNumber = table.Column<int>(type: "int", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Outcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SafeFailureCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                PolicySnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                FailureClass = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                FailureConfigurationRevision = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SantaClausDeliveryAttempts", x => x.AttemptId);
                table.ForeignKey(
                    name: "FK_SantaClausDeliveryAttempts_SantaClausOutbox_EventId",
                    column: x => x.EventId,
                    principalSchema: "dbo",
                    principalTable: "SantaClausOutbox",
                    principalColumn: "EventId");
            });

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausDeliveryAttempts_EventId_RetryCycle_AttemptNumber",
            schema: "dbo",
            table: "SantaClausDeliveryAttempts",
            columns: new[] { "EventId", "RetryCycle", "AttemptNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausEvaluationJobs_LetterId_InputRevision",
            schema: "dbo",
            table: "SantaClausEvaluationJobs",
            columns: new[] { "LetterId", "InputRevision" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausEvaluationJobs_Status_NextAttemptAtUtc_LeaseUntilUtc",
            schema: "dbo",
            table: "SantaClausEvaluationJobs",
            columns: new[] { "Status", "NextAttemptAtUtc", "LeaseUntilUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausHistory_LetterId_CommittedCaseVersion",
            schema: "dbo",
            table: "SantaClausHistory",
            columns: new[] { "LetterId", "CommittedCaseVersion" });

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausHistory_WishId",
            schema: "dbo",
            table: "SantaClausHistory",
            column: "WishId");

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausInbox_LetterId",
            schema: "dbo",
            table: "SantaClausInbox",
            column: "LetterId");

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausLetters_ReceivedAtUtc_LetterId",
            schema: "dbo",
            table: "SantaClausLetters",
            columns: new[] { "ReceivedAtUtc", "LetterId" });

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausLetters_Source_SourceEventId",
            schema: "dbo",
            table: "SantaClausLetters",
            columns: new[] { "Source", "SourceEventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausOutbox_LetterId",
            schema: "dbo",
            table: "SantaClausOutbox",
            column: "LetterId");

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausOutbox_State_NextAttemptAtUtc_LeaseUntilUtc",
            schema: "dbo",
            table: "SantaClausOutbox",
            columns: new[] { "State", "NextAttemptAtUtc", "LeaseUntilUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausOutbox_WishId",
            schema: "dbo",
            table: "SantaClausOutbox",
            column: "WishId");

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausQuarantine_Namespace_Entity_PartitionId_SequenceNumber",
            schema: "dbo",
            table: "SantaClausQuarantine",
            columns: new[] { "Namespace", "Entity", "PartitionId", "SequenceNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausQuarantine_PayloadHash",
            schema: "dbo",
            table: "SantaClausQuarantine",
            column: "PayloadHash");

        migrationBuilder.CreateIndex(
            name: "IX_SantaClausWishes_LetterId_Ordinal",
            schema: "dbo",
            table: "SantaClausWishes",
            columns: new[] { "LetterId", "Ordinal" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SantaClausDeliveryAttempts",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "SantaClausEvaluationJobs",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "SantaClausHistory",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "SantaClausInbox",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "SantaClausQuarantine",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "SantaClausOutbox",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "SantaClausWishes",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "SantaClausLetters",
            schema: "dbo");
    }
}
