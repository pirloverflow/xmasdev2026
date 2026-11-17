namespace Pirloverflow.SaaS.Children.Domain;

public sealed record RegisteredWish(
    Guid WishId,
    int Ordinal,
    string OriginalText,
    string? OriginalQuantityText);
