namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ILetterWishAnalyzer
{
    Task<WishAnalysisResult> AnalyzeAsync(
        string originalText,
        CancellationToken cancellationToken);
}

public sealed record AnalyzedWish(string OriginalText, string? OriginalQuantityText);

public enum WishAnalysisOutcome
{
    Success,
    TransientFailure,
    Refusal,
    InvalidOutput
}

public sealed class WishAnalysisResult
{
    private WishAnalysisResult(
        WishAnalysisOutcome outcome,
        IReadOnlyList<AnalyzedWish> wishes,
        string? safeErrorCode,
        TimeSpan? retryAfter)
    {
        Outcome = outcome;
        Wishes = wishes;
        SafeErrorCode = safeErrorCode;
        RetryAfter = retryAfter;
    }

    public WishAnalysisOutcome Outcome { get; }

    public IReadOnlyList<AnalyzedWish> Wishes { get; }

    public string? SafeErrorCode { get; }

    public TimeSpan? RetryAfter { get; }

    public static WishAnalysisResult Success(IReadOnlyList<AnalyzedWish> wishes)
    {
        ArgumentNullException.ThrowIfNull(wishes);
        return new WishAnalysisResult(WishAnalysisOutcome.Success, wishes, null, null);
    }

    public static WishAnalysisResult TransientFailure(string safeErrorCode, TimeSpan? retryAfter = null) =>
        Failure(WishAnalysisOutcome.TransientFailure, safeErrorCode, retryAfter);

    public static WishAnalysisResult Refusal(string safeErrorCode) =>
        Failure(WishAnalysisOutcome.Refusal, safeErrorCode, null);

    public static WishAnalysisResult InvalidOutput(string safeErrorCode) =>
        Failure(WishAnalysisOutcome.InvalidOutput, safeErrorCode, null);

    private static WishAnalysisResult Failure(
        WishAnalysisOutcome outcome,
        string safeErrorCode,
        TimeSpan? retryAfter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(safeErrorCode);
        if (retryAfter is { } delay && delay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(retryAfter));
        }

        return new WishAnalysisResult(outcome, Array.Empty<AnalyzedWish>(), safeErrorCode, retryAfter);
    }
}
