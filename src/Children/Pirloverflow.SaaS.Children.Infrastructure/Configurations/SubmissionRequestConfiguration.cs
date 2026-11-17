using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class SubmissionRequestConfiguration : IEntityTypeConfiguration<SubmissionRequestRecord>
{
    public void Configure(EntityTypeBuilder<SubmissionRequestRecord> builder)
    {
        builder.ToTable("ChildrenSubmissionRequests");
        builder.HasKey(record => record.RequestId);
        builder.Property(record => record.RequestId).HasColumnName("RequestId").ValueGeneratedNever();
        builder.Property(record => record.LetterId).HasColumnName("LetterId").IsRequired();
        builder.Property(record => record.RequestBodyHash).HasMaxLength(64);
        builder.Property(record => record.ContractVersion).HasDefaultValue(1).IsRequired();
        builder.HasIndex(record => record.LetterId).IsUnique();
        builder.HasOne<LetterRecord>()
            .WithMany()
            .HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
