using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class IntegrationEventConfiguration : IEntityTypeConfiguration<IntegrationEventRecord>
{
    public void Configure(EntityTypeBuilder<IntegrationEventRecord> builder)
    {
        builder.ToTable("ChildrenIntegrationEvents");
        builder.HasKey(record => record.EventId);
        builder.Property(record => record.EventId).HasColumnName("EventId").ValueGeneratedNever();
        builder.Property(record => record.LetterId).HasColumnName("LetterId").IsRequired();
        builder.Property(record => record.RequestId).HasColumnName("RequestId").IsRequired();
        builder.Property(record => record.EventType)
            .HasMaxLength(128)
            .HasDefaultValue("children.letter-submitted.v1")
            .IsRequired();
        builder.Property(record => record.OccurredAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.PayloadUtf8)
            .HasColumnType("varbinary(max)")
            .HasMaxLength(131072)
            .IsRequired();
        builder.Property(record => record.TraceParent).HasMaxLength(256);
        builder.Property(record => record.TraceState).HasMaxLength(512);
        builder.HasIndex(record => record.LetterId).IsUnique();
        builder.HasIndex(record => record.RequestId).IsUnique();
        builder.HasOne<LetterRecord>()
            .WithMany()
            .HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SubmissionRequestRecord>()
            .WithMany()
            .HasForeignKey(record => record.RequestId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
