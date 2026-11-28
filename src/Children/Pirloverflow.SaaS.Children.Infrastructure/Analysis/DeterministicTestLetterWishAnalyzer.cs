using Pirloverflow.SaaS.Children.Application.Abstractions;

namespace Pirloverflow.SaaS.Children.Infrastructure.Analysis;

public sealed class DeterministicTestLetterWishAnalyzer : ILetterWishAnalyzer
{
    public Task<WishAnalysisResult> AnalyzeAsync(
        string originalText,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string marker = "vorrei ";
        var markerIndex = originalText.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return Task.FromResult(WishAnalysisResult.Success(Array.Empty<AnalyzedWish>()));
        }

        var wishStart = markerIndex + marker.Length;
        var wishEnd = originalText.IndexOfAny(['.', '!', '?'], wishStart);
        if (wishEnd < 0)
        {
            wishEnd = originalText.Length;
        }

        var wishText = originalText[wishStart..wishEnd];
        return Task.FromResult(
            WishAnalysisResult.Success([new AnalyzedWish(wishText, null)]));
    }
}
