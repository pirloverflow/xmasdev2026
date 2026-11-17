using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Configurations;

public sealed class HistoryOutboxConfiguration :
    IEntityTypeConfiguration<SantaClausHistoryRecord>,
    IEntityTypeConfiguration<SantaClausOutboxRecord>,
    IEntityTypeConfiguration<SantaClausDeliveryAttemptRecord>
{
    public void Configure(EntityTypeBuilder<SantaClausHistoryRecord> builder)
    {
        builder.ToTable("SantaClausHistory");
        builder.HasKey(record => record.HistoryId);
        builder.Property(record => record.HistoryId).ValueGeneratedNever();
        builder.Property(record => record.OccurrenceType).HasMaxLength(64).IsRequired();
        builder.Property(record => record.PriorOutcome).HasMaxLength(64);
        builder.Property(record => record.NewOutcome).HasMaxLength(64);
        builder.Property(record => record.Authority).HasMaxLength(128).IsRequired();
        builder.Property(record => record.Reason).HasColumnType("nvarchar(max)");
        builder.Property(record => record.OccurredAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.HasIndex(record => new { record.LetterId, record.CommittedCaseVersion });
        builder.HasOne<SantaClausLetterRecord>().WithMany().HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SantaClausWishRecord>().WithMany().HasForeignKey(record => record.WishId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    public void Configure(EntityTypeBuilder<SantaClausOutboxRecord> builder)
    {
        builder.ToTable("SantaClausOutbox");
        builder.HasKey(record => record.EventId);
        builder.Property(record => record.EventId).ValueGeneratedNever();
        builder.Property(record => record.EventType).HasMaxLength(128).IsRequired();
        builder.Property(record => record.Destination).HasMaxLength(24).IsRequired();
        builder.Property(record => record.BodyUtf8).HasColumnType("varbinary(max)").IsRequired();
        builder.Property(record => record.TraceParent).HasMaxLength(256);
        builder.Property(record => record.TraceState).HasMaxLength(512);
        builder.Property(record => record.CreatedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.State).HasMaxLength(24).IsRequired();
        builder.Property(record => record.LeaseUntilUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.NextAttemptAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.LastSafeErrorCode).HasMaxLength(128);
        builder.Property(record => record.CycleStartedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.CycleDeadlineUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.RetryPolicySnapshot).HasColumnType("nvarchar(max)");
        builder.Property(record => record.FailureClass).HasMaxLength(32);
        builder.Property(record => record.FailureConfigurationRevision).HasMaxLength(128);
        builder.HasIndex(record => new { record.State, record.NextAttemptAtUtc, record.LeaseUntilUtc });
        builder.HasOne<SantaClausLetterRecord>().WithMany().HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SantaClausWishRecord>().WithMany().HasForeignKey(record => record.WishId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    public void Configure(EntityTypeBuilder<SantaClausDeliveryAttemptRecord> builder)
    {
        builder.ToTable("SantaClausDeliveryAttempts");
        builder.HasKey(record => record.AttemptId);
        builder.Property(record => record.AttemptId).ValueGeneratedNever();
        builder.Property(record => record.StartedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.EndedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.Outcome).HasMaxLength(32).IsRequired();
        builder.Property(record => record.SafeFailureCode).HasMaxLength(128);
        builder.Property(record => record.PolicySnapshot).HasColumnType("nvarchar(max)");
        builder.Property(record => record.FailureClass).HasMaxLength(32);
        builder.Property(record => record.FailureConfigurationRevision).HasMaxLength(128);
        builder.HasIndex(record => new { record.EventId, record.RetryCycle, record.AttemptNumber });
        builder.HasOne<SantaClausOutboxRecord>().WithMany().HasForeignKey(record => record.EventId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
