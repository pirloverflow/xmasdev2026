using Pirloverflow.SaaS.Children.Application.Abstractions;

namespace Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

public sealed class WishEvidenceValidator
{
    public WishEvidenceValidationResult Validate(
        Guid letterId,
        string originalText,
        IReadOnlyList<AnalyzedWish> wishes)
    {
        ArgumentNullException.ThrowIfNull(originalText);
        ArgumentNullException.ThrowIfNull(wishes);
        if (letterId == Guid.Empty)
        {
            throw new ArgumentException("A non-empty letter identifier is required.", nameof(letterId));
        }

        var registeredWishes = new List<RegisteredWish>(wishes.Count);
        var searchStart = 0;
        foreach (var wish in wishes)
        {
            if (wish is null
                || string.IsNullOrWhiteSpace(wish.OriginalText)
                || (wish.OriginalQuantityText is not null
                    && (string.IsNullOrWhiteSpace(wish.OriginalQuantityText)
                        || !wish.OriginalText.Contains(wish.OriginalQuantityText, StringComparison.Ordinal))))
            {
                return WishEvidenceValidationResult.Invalid("invalid_wish_evidence");
            }

            var evidenceIndex = originalText.IndexOf(wish.OriginalText, searchStart, StringComparison.Ordinal);
            if (evidenceIndex < 0)
            {
                return WishEvidenceValidationResult.Invalid("wish_not_found_in_original");
            }

            searchStart = evidenceIndex + wish.OriginalText.Length;
            registeredWishes.Add(new RegisteredWish(
                Guid.NewGuid(),
                letterId,
                registeredWishes.Count + 1,
                wish.OriginalText,
                wish.OriginalQuantityText));
        }

        return WishEvidenceValidationResult.Valid(registeredWishes);
    }
}

public sealed record WishEvidenceValidationResult(
    bool IsValid,
    IReadOnlyList<RegisteredWish> Wishes,
    string? SafeErrorCode)
{
    public static WishEvidenceValidationResult Valid(IReadOnlyList<RegisteredWish> wishes) =>
        new(true, wishes, null);

    public static WishEvidenceValidationResult Invalid(string safeErrorCode) =>
        new(false, Array.Empty<RegisteredWish>(), safeErrorCode);
}
