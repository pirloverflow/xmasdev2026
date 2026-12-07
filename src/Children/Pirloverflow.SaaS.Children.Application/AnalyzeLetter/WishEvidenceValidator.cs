namespace Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

public sealed record AnalyzedWish(string OriginalText, string? OriginalQuantityText);

public static class WishEvidenceValidator
{
    public static bool IsValid(string originalText, IReadOnlyList<AnalyzedWish> wishes)
    {
        ArgumentNullException.ThrowIfNull(originalText);
        ArgumentNullException.ThrowIfNull(wishes);

        var nextPosition = 0;
        foreach (var wish in wishes)
        {
            if (wish is null || string.IsNullOrWhiteSpace(wish.OriginalText)
                || (wish.OriginalQuantityText is not null
                    && (string.IsNullOrWhiteSpace(wish.OriginalQuantityText)
                        || !wish.OriginalText.Contains(wish.OriginalQuantityText, StringComparison.Ordinal))))
            {
                return false;
            }

            var position = originalText.IndexOf(wish.OriginalText, nextPosition, StringComparison.Ordinal);
            if (position < 0)
            {
                return false;
            }

            nextPosition = position + wish.OriginalText.Length;
        }

        return true;
    }
}
