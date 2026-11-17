using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Configurations;

public sealed class WishConfiguration : IEntityTypeConfiguration<SantaClausWishRecord>
{
    public void Configure(EntityTypeBuilder<SantaClausWishRecord> builder)
    {
        builder.ToTable("SantaClausWishes", table =>
            table.HasCheckConstraint("CK_SantaClausWishes_Ordinal", "[Ordinal] >= 1"));
        builder.HasKey(record => record.WishId);
        builder.Property(record => record.WishId).ValueGeneratedNever();
        builder.Property(record => record.LetterId).IsRequired();
        builder.Property(record => record.Ordinal).IsRequired();
        builder.Property(record => record.OriginalText).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.OriginalQuantityText).HasColumnType("nvarchar(max)");
        builder.Property(record => record.ReviewState).HasMaxLength(32).IsRequired();
        builder.Property(record => record.DecisionState).HasMaxLength(32).IsRequired();
        builder.Property(record => record.InterpretedGift).HasColumnType("nvarchar(max)");
        builder.HasIndex(record => new { record.LetterId, record.Ordinal }).IsUnique();
        builder.HasOne<SantaClausLetterRecord>()
            .WithMany()
            .HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
