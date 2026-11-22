using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class OutboxDeliveryConfiguration : IEntityTypeConfiguration<OutboxDeliveryRecord>
{
    public void Configure(EntityTypeBuilder<OutboxDeliveryRecord> builder)
    {
        builder.ToTable("ChildrenOutboxDeliveries");
        builder.HasKey(record => record.EventId);
        builder.Property(record => record.EventId).HasColumnName("EventId").ValueGeneratedNever();
        builder.Property(record => record.State).HasMaxLength(16).HasDefaultValue("Pending").IsRequired();
        builder.Property(record => record.AttemptCount).HasColumnType("bigint").HasDefaultValue(0L).IsRequired();
        builder.Property(record => record.AttemptNumber).HasDefaultValue(0).IsRequired();
        builder.Property(record => record.RetryCycle).HasDefaultValue(1).IsRequired();
        builder.Property(record => record.CycleAttemptCount).HasDefaultValue(0).IsRequired();
        builder.Property(record => record.CycleStartedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.CycleDeadlineUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.RetryPolicySnapshot).HasColumnType("nvarchar(max)");
        builder.Property(record => record.FailureClass).HasMaxLength(32);
        builder.Property(record => record.FailureConfigurationRevision).HasMaxLength(128);
        builder.Property(record => record.NextAttemptAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.LeaseId);
        builder.Property(record => record.LeaseUntilUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.ActiveAttemptId);
        builder.Property(record => record.ActiveAttemptStartedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.PublishedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.LastErrorCode).HasMaxLength(128);
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.HasIndex(record => new { record.State, record.NextAttemptAtUtc });
        builder.HasOne<IntegrationEventRecord>()
            .WithMany()
            .HasForeignKey(record => record.EventId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
