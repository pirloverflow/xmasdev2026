namespace Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

public sealed class LetterAnalysisRetryPolicy
{
    private readonly Func<double> _nextJitterSample;

    public LetterAnalysisRetryPolicy(
        int maxAttempts,
        int initialBackoffSeconds,
        int maximumBackoffSeconds,
        Func<double>? nextJitterSample = null)
    {
        if (maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));
        }

        if (initialBackoffSeconds < 1 || maximumBackoffSeconds < initialBackoffSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(initialBackoffSeconds));
        }

        MaxAttempts = maxAttempts;
        InitialBackoffSeconds = initialBackoffSeconds;
        MaximumBackoffSeconds = maximumBackoffSeconds;
        _nextJitterSample = nextJitterSample ?? Random.Shared.NextDouble;
    }

    public int MaxAttempts { get; }

    public int InitialBackoffSeconds { get; }

    public int MaximumBackoffSeconds { get; }

    public DateTimeOffset? GetNextRetryAtUtc(
        int attemptCount,
        DateTimeOffset nowUtc,
        TimeSpan? retryAfter = null)
    {
        if (attemptCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(attemptCount));
        }

        if (attemptCount >= MaxAttempts)
        {
            return null;
        }

        var exponentialSeconds = InitialBackoffSeconds * Math.Pow(2, attemptCount - 1);
        var baseSeconds = retryAfter?.TotalSeconds ?? exponentialSeconds;
        baseSeconds = Math.Clamp(baseSeconds, InitialBackoffSeconds, MaximumBackoffSeconds);
        var jitterSample = _nextJitterSample();
        if (jitterSample is < 0 or > 1)
        {
            throw new InvalidOperationException("The retry jitter source must return a value between zero and one.");
        }

        var jitteredSeconds = Math.Clamp(
            baseSeconds * (0.8 + (0.4 * jitterSample)),
            InitialBackoffSeconds,
            MaximumBackoffSeconds);
        return nowUtc.AddSeconds(jitteredSeconds);
    }
}
