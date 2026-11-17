using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public static class ChildrenOutboxPolicy
{
    public static string SerializeSnapshot(ChildrenOptions.RetryOptions options) =>
        JsonSerializer.Serialize(new
        {
            options.MaxAttempts,
            options.InitialDelaySeconds,
            options.MaxDelaySeconds,
            options.MaxElapsedSeconds,
            options.AttemptTimeoutSeconds,
            options.ConfigurationRevision
        });

    public static DateTimeOffset RetryAt(
        DateTimeOffset failedAtUtc,
        int cycleAttemptCount,
        ChildrenOptions.RetryOptions options)
    {
        var exponent = Math.Clamp(cycleAttemptCount - 1, 0, 30);
        var seconds = Math.Min(
            options.MaxDelaySeconds,
            options.InitialDelaySeconds * Math.Pow(2, exponent));
        return failedAtUtc.AddSeconds(seconds);
    }

    public static bool IsExhausted(
        int cycleAttemptCount,
        DateTimeOffset nowUtc,
        DateTimeOffset cycleDeadlineUtc,
        DateTimeOffset? nextAttemptAtUtc,
        ChildrenOptions.RetryOptions options) =>
        cycleAttemptCount >= options.MaxAttempts
        || nowUtc >= cycleDeadlineUtc
        || (nextAttemptAtUtc.HasValue && nextAttemptAtUtc.Value >= cycleDeadlineUtc);

    public static TimeSpan AttemptTimeout(
        DateTimeOffset nowUtc,
        DateTimeOffset cycleDeadlineUtc,
        ChildrenOptions.RetryOptions options)
    {
        var remaining = cycleDeadlineUtc - nowUtc;
        return remaining < TimeSpan.FromSeconds(options.AttemptTimeoutSeconds)
            ? remaining
            : TimeSpan.FromSeconds(options.AttemptTimeoutSeconds);
    }
}
