using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Configurations;

public sealed class IntakeRecordsConfiguration :
    IEntityTypeConfiguration<SantaClausInboxRecord>,
    IEntityTypeConfiguration<SantaClausQuarantineRecord>,
    IEntityTypeConfiguration<SantaClausEvaluationJobRecord>
{
    public void Configure(EntityTypeBuilder<SantaClausInboxRecord> builder)
    {
        builder.ToTable("SantaClausInbox");
        builder.HasKey(record => new { record.Source, record.EventId });
        builder.Property(record => record.Source).HasMaxLength(200).IsRequired();
        builder.Property(record => record.EventId).ValueGeneratedNever();
        builder.Property(record => record.EventType).HasMaxLength(128).IsRequired();
        builder.Property(record => record.PayloadHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.Transport).HasMaxLength(32).IsRequired();
        builder.Property(record => record.ReceivedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.AppliedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.Namespace).HasMaxLength(253);
        builder.Property(record => record.Entity).HasMaxLength(256);
        builder.Property(record => record.PartitionId).HasMaxLength(128);
        builder.HasIndex(record => record.LetterId);
    }

    public void Configure(EntityTypeBuilder<SantaClausQuarantineRecord> builder)
    {
        builder.ToTable("SantaClausQuarantine");
        builder.HasKey(record => record.QuarantineId);
        builder.Property(record => record.QuarantineId).ValueGeneratedNever();
        builder.Property(record => record.Namespace).HasMaxLength(253);
        builder.Property(record => record.Entity).HasMaxLength(256);
        builder.Property(record => record.PartitionId).HasMaxLength(128);
        builder.Property(record => record.OriginalBytes).HasColumnType("varbinary(max)").IsRequired();
        builder.Property(record => record.MetadataJson).HasColumnType("nvarchar(max)");
        builder.Property(record => record.PayloadHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.SafeErrorCode).HasMaxLength(128).IsRequired();
        builder.Property(record => record.Status).HasMaxLength(24).IsRequired();
        builder.Property(record => record.FirstSeenAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.ResolutionHistoryJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.HasIndex(record => new { record.Namespace, record.Entity, record.PartitionId, record.SequenceNumber });
        builder.HasIndex(record => record.PayloadHash);
    }

    public void Configure(EntityTypeBuilder<SantaClausEvaluationJobRecord> builder)
    {
        builder.ToTable("SantaClausEvaluationJobs", table =>
        {
            table.HasCheckConstraint("CK_SantaClausEvaluationJobs_AttemptNumber", "[AttemptNumber] >= 0");
            table.HasCheckConstraint("CK_SantaClausEvaluationJobs_RetryCycle", "[RetryCycle] >= 1");
            table.HasCheckConstraint("CK_SantaClausEvaluationJobs_CycleAttemptCount", "[CycleAttemptCount] >= 0");
        });
        builder.HasKey(record => record.JobId);
        builder.Property(record => record.JobId).ValueGeneratedNever();
        builder.Property(record => record.Status).HasMaxLength(24).IsRequired();
        builder.Property(record => record.NextAttemptAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.LeaseUntilUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.LastSafeErrorCode).HasMaxLength(128);
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.Property(record => record.CycleStartedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.CycleDeadlineUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.RetryPolicySnapshot).HasColumnType("nvarchar(max)");
        builder.Property(record => record.FailureClass).HasMaxLength(32);
        builder.Property(record => record.FailureConfigurationRevision).HasMaxLength(128);
        builder.HasIndex(record => new { record.LetterId, record.InputRevision }).IsUnique();
        builder.HasIndex(record => new { record.Status, record.NextAttemptAtUtc, record.LeaseUntilUtc });
        builder.HasOne<SantaClausLetterRecord>()
            .WithMany()
            .HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
