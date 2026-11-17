using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class ReplayRequestConfiguration : IEntityTypeConfiguration<ChildrenReplayRequestRecord>
{
    public void Configure(EntityTypeBuilder<ChildrenReplayRequestRecord> builder)
    {
        builder.ToTable("ChildrenReplayRequests");
        builder.HasKey(record => record.RequestId);
        builder.Property(record => record.RequestId).ValueGeneratedNever();
        builder.Property(record => record.RequestHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.ProducerNamespace).HasMaxLength(253).IsRequired();
        builder.Property(record => record.EventHubName).HasMaxLength(256).IsRequired();
        builder.Property(record => record.FromUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.Reason).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.CapturedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.State).HasMaxLength(24).IsRequired();
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.HasIndex(record => new { record.ProducerNamespace, record.EventHubName, record.State })
            .HasDatabaseName("IX_ChildrenReplayRequests_ActiveTarget")
            .HasFilter("[State] IN ('Pending', 'Running')")
            .IsUnique();
    }
}
