using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class LetterDomainEventConfiguration : IEntityTypeConfiguration<LetterDomainEventRecord>
{
    public void Configure(EntityTypeBuilder<LetterDomainEventRecord> builder)
    {
        builder.ToTable("ChildrenDomainEvents", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_ChildrenDomainEvents_Identifiers",
                "[DomainEventId] <> '00000000-0000-0000-0000-000000000000' AND [LetterId] <> '00000000-0000-0000-0000-000000000000' AND [RequestId] <> '00000000-0000-0000-0000-000000000000'");
            table.HasCheckConstraint("CK_ChildrenDomainEvents_StreamVersion", "[StreamVersion] > 0");
            table.HasCheckConstraint("CK_ChildrenDomainEvents_SchemaVersion", "[SchemaVersion] = 1");
            table.HasCheckConstraint(
                "CK_ChildrenDomainEvents_EventType",
                "[EventType] = 'children.letter-registered.v1'");
        });
        builder.HasKey(record => record.DomainEventId);
        builder.Property(record => record.DomainEventId).ValueGeneratedNever();
        builder.Property(record => record.EventType).HasMaxLength(128).IsRequired();
        builder.Property(record => record.SchemaVersion).HasColumnType("int").IsRequired();
        builder.Property(record => record.StreamVersion).HasColumnType("int").IsRequired();
        builder.Property(record => record.OccurredAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.TraceParent).HasMaxLength(256);
        builder.Property(record => record.TraceState).HasMaxLength(512);
        builder.HasIndex(record => new { record.LetterId, record.StreamVersion }).IsUnique();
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
