using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class RegisteredWishConfiguration : IEntityTypeConfiguration<RegisteredWishRecord>
{
    public void Configure(EntityTypeBuilder<RegisteredWishRecord> builder)
    {
        builder.ToTable("ChildrenRegisteredWishes", table =>
            table.HasCheckConstraint("CK_ChildrenRegisteredWishes_Ordinal", "[Ordinal] >= 1"));
        builder.HasKey(record => record.WishId);
        builder.Property(record => record.WishId).ValueGeneratedNever();
        builder.Property(record => record.LetterId).IsRequired();
        builder.Property(record => record.Ordinal).IsRequired();
        builder.Property(record => record.OriginalText).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.OriginalQuantityText).HasColumnType("nvarchar(max)");
        builder.HasIndex(record => new { record.LetterId, record.Ordinal }).IsUnique();
        builder.HasOne<LetterRecord>()
            .WithMany()
            .HasForeignKey(record => record.LetterId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
