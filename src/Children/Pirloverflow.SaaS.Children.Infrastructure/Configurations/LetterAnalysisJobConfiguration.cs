using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class LetterAnalysisJobConfiguration : IEntityTypeConfiguration<LetterAnalysisJobRecord>
{
    public void Configure(EntityTypeBuilder<LetterAnalysisJobRecord> builder)
    {
        builder.ToTable("ChildrenLetterAnalysisJobs", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_ChildrenLetterAnalysisJobs_Identifiers",
                "[DomainEventId] <> '00000000-0000-0000-0000-000000000000' AND [LetterId] <> '00000000-0000-0000-0000-000000000000' AND [PlannedIntegrationEventId] <> '00000000-0000-0000-0000-000000000000'");
            table.HasCheckConstraint("CK_ChildrenLetterAnalysisJobs_AttemptCount", "[AttemptCount] >= 0");
            table.HasCheckConstraint(
                "CK_ChildrenLetterAnalysisJobs_State",
                "[State] IN ('Pending', 'Leased', 'RetryWaiting', 'Blocked', 'Completed', 'Discarded')");
            table.HasCheckConstraint(
                "CK_ChildrenLetterAnalysisJobs_Lease",
                "([State] = 'Leased' AND [LeaseId] IS NOT NULL AND [LeaseUntilUtc] IS NOT NULL) OR ([State] <> 'Leased' AND [LeaseId] IS NULL AND [LeaseUntilUtc] IS NULL)");
            table.HasCheckConstraint(
                "CK_ChildrenLetterAnalysisJobs_RetryAt",
                "([State] = 'RetryWaiting' AND [NextAttemptAtUtc] IS NOT NULL) OR ([State] <> 'RetryWaiting' AND [NextAttemptAtUtc] IS NULL)");
            table.HasCheckConstraint(
                "CK_ChildrenLetterAnalysisJobs_Terminal",
                "([State] IN ('Completed', 'Discarded') AND [CompletedAtUtc] IS NOT NULL) OR ([State] NOT IN ('Completed', 'Discarded') AND [CompletedAtUtc] IS NULL)");
            table.HasCheckConstraint(
                "CK_ChildrenLetterAnalysisJobs_DiscardReason",
                "([State] = 'Discarded' AND [DiscardReason] = 'no_explicit_wishes') OR ([State] <> 'Discarded' AND [DiscardReason] IS NULL)");
        });
        builder.HasKey(record => record.DomainEventId);
        builder.Property(record => record.DomainEventId).ValueGeneratedNever();
        builder.Property(record => record.LetterId).IsRequired();
        builder.Property(record => record.PlannedIntegrationEventId).ValueGeneratedNever();
        builder.Property(record => record.State).HasMaxLength(24).IsRequired();
        builder.Property(record => record.AnalysisRevision).HasMaxLength(128).IsRequired();
        builder.Property(record => record.AttemptCount).HasColumnType("int").IsRequired();
        builder.Property(record => record.NextAttemptAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.LeaseId);
        builder.Property(record => record.LeaseUntilUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.Property(record => record.LastErrorCode).HasMaxLength(128);
        builder.Property(record => record.CompletedAtUtc).HasColumnType("datetimeoffset");
        builder.Property(record => record.DiscardReason).HasMaxLength(64);
        builder.HasIndex(record => record.LetterId).IsUnique();
        builder.HasIndex(record => record.PlannedIntegrationEventId).IsUnique();
        builder.HasIndex(record => new { record.State, record.NextAttemptAtUtc, record.LeaseUntilUtc });
        builder.HasOne<LetterDomainEventRecord>()
            .WithMany()
            .HasForeignKey(record => record.DomainEventId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<LetterRecord>()
            .WithMany()
            .HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
