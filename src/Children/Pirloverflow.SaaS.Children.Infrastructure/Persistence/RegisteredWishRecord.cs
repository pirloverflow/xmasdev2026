namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class RegisteredWishRecord
{
    public Guid WishId { get; set; }

    public Guid LetterId { get; set; }

    public int Ordinal { get; set; }

    public required string OriginalText { get; set; }

    public string? OriginalQuantityText { get; set; }
}
