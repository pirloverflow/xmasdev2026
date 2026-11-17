using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class ReplayItemConfiguration : IEntityTypeConfiguration<ChildrenReplayItemRecord>
{
    public void Configure(EntityTypeBuilder<ChildrenReplayItemRecord> builder)
    {
        builder.ToTable("ChildrenReplayItems", table =>
            table.HasCheckConstraint(
                "CK_ChildrenReplayItems_AssignedCycle",
                "([AssignedRetryCycle] IS NULL OR [AssignedRetryCycle] > 0) AND "
                + "([State] NOT IN ('Queued', 'Succeeded') OR [AssignedRetryCycle] IS NOT NULL)"));
        builder.HasKey(record => new { record.RequestId, record.EventId });
        builder.Property(record => record.AssignedRetryCycle);
        builder.Property(record => record.State).HasMaxLength(24).IsRequired();
        builder.Property(record => record.LastSafeErrorCode).HasMaxLength(128);
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.HasIndex(record => new { record.RequestId, record.State });
        builder.HasIndex(record => new { record.EventId, record.AssignedRetryCycle });
        builder.HasOne<ChildrenReplayRequestRecord>()
            .WithMany(request => request.Items)
            .HasForeignKey(record => record.RequestId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<IntegrationEventRecord>()
            .WithMany()
            .HasForeignKey(record => record.EventId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
