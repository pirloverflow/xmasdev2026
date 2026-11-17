using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Configurations;

public sealed class LetterCaseConfiguration : IEntityTypeConfiguration<SantaClausLetterRecord>
{
    public void Configure(EntityTypeBuilder<SantaClausLetterRecord> builder)
    {
        builder.ToTable("SantaClausLetters", table =>
        {
            table.HasCheckConstraint("CK_SantaClausLetters_SeasonYear", "[SeasonYear] BETWEEN 1 AND 9999");
            table.HasCheckConstraint("CK_SantaClausLetters_RegistrationVersion", "[RegistrationVersion] >= 1");
            table.HasCheckConstraint("CK_SantaClausLetters_InputRevision", "[InputRevision] >= 1");
        });
        builder.HasKey(record => record.LetterId);
        builder.Property(record => record.LetterId).ValueGeneratedNever();
        builder.Property(record => record.ChildReference).IsRequired();
        builder.Property(record => record.SeasonYear).IsRequired();
        builder.Property(record => record.ChildName).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.ChildEmail).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.OriginalText).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.SubmittedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.ReceivedAtUtc).HasColumnType("datetimeoffset").IsRequired();
        builder.Property(record => record.Source).HasMaxLength(200).IsRequired();
        builder.Property(record => record.RegistrationHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.RegistrationVersion).HasDefaultValue(2).IsRequired();
        builder.Property(record => record.InputRevision).HasDefaultValue(1).IsRequired();
        builder.Property(record => record.AggregateVersion).HasDefaultValue(1).IsRequired();
        builder.Property(record => record.CaseVersion).HasColumnType("bigint").HasDefaultValue(1L).IsRequired();
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.Property(record => record.IntakeState).HasMaxLength(32).IsRequired();
        builder.Property(record => record.EvaluationState).HasMaxLength(32).IsRequired();
        builder.HasIndex(record => new { record.ReceivedAtUtc, record.LetterId });
        builder.HasIndex(record => new { record.Source, record.SourceEventId }).IsUnique();
    }
}
