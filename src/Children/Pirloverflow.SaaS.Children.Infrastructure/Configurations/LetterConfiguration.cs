using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class LetterConfiguration : IEntityTypeConfiguration<LetterRecord>
{
    public void Configure(EntityTypeBuilder<LetterRecord> builder)
    {
        builder.ToTable("ChildrenLetters");
        builder.HasKey(record => record.LetterId);
        builder.Property(record => record.LetterId).HasColumnName("LetterId");
        builder.Property(record => record.ChildName).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.ChildEmail).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.OriginalText).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.SubmittedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.AggregateVersion).HasColumnType("int").HasDefaultValue(1).IsRequired();
        builder.Property(record => record.ChildReference);
        builder.Property(record => record.SeasonYear);
        builder.Property(record => record.RegistrationVersion);
    }
}
