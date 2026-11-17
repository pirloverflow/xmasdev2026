using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class ChildrenOutboxAttemptConfiguration : IEntityTypeConfiguration<ChildrenOutboxAttemptRecord>
{
    public void Configure(EntityTypeBuilder<ChildrenOutboxAttemptRecord> builder)
    {
        builder.ToTable("ChildrenOutboxAttempts");
        builder.HasKey(record => record.AttemptId);
        builder.Property(record => record.AttemptId).ValueGeneratedNever();
        builder.Property(record => record.EventId).IsRequired();
        builder.Property(record => record.AttemptNumber).IsRequired();
        builder.Property(record => record.RetryCycle).IsRequired();
        builder.Property(record => record.StartedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.EndedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.Outcome).HasMaxLength(32).IsRequired();
        builder.Property(record => record.FailureClass).HasMaxLength(32);
        builder.Property(record => record.SafeFailureCode).HasMaxLength(128);
        builder.Property(record => record.ConfigurationRevision).HasMaxLength(128);
        builder.HasIndex(record => new { record.EventId, record.AttemptNumber }).IsUnique();
        builder.HasOne<IntegrationEventRecord>()
            .WithMany()
            .HasForeignKey(record => record.EventId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
