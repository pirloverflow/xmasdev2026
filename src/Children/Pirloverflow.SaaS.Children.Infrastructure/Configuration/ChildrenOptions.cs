using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configuration;

public sealed class ChildrenOptions
{
    public const string SectionName = "Children";

    public bool? UseLocalTransports { get; set; }

    public string? EventHubsNamespace { get; set; }

    public string EventHubName { get; set; } = "children-letters";

    public int SeasonYear { get; set; } = 2026;

    public string? ReplayRequestId { get; set; }

    public string? ReplayFromUtc { get; set; }

    public string? ReplayReason { get; set; }

    public OutboxOptions Outbox { get; set; } = new();

    public sealed class OutboxOptions
    {
        public RetryOptions Retry { get; set; } = new();
    }

    public sealed class RetryOptions
    {
        public int MaxAttempts { get; set; } = 8;

        public int InitialDelaySeconds { get; set; } = 5;

        public int MaxDelaySeconds { get; set; } = 60;

        public int MaxElapsedSeconds { get; set; } = 900;

        public int AttemptTimeoutSeconds { get; set; } = 30;

        public string ConfigurationRevision { get; set; } = "initial";
    }
}

public sealed class ChildrenOptionsValidator(IConfiguration configuration) : IValidateOptions<ChildrenOptions>
{
    private static readonly Regex ExplicitUtcSuffix = new(
        "(?:Z|\\+00:00)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NamespacePattern = new(
        "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\.servicebus\\.windows\\.net$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex EventHubNamePattern = new(
        "^[A-Za-z0-9][A-Za-z0-9._-]{0,255}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public ValidateOptionsResult Validate(string? name, ChildrenOptions options)
    {
        var failures = new List<string>();
        var retry = options.Outbox.Retry;
        if (retry.MaxAttempts <= 0
            || retry.InitialDelaySeconds <= 0
            || retry.MaxDelaySeconds <= 0
            || retry.MaxElapsedSeconds <= 0
            || retry.AttemptTimeoutSeconds <= 0)
        {
            failures.Add("Children:Outbox:Retry values must all be positive integers.");
        }

        if (retry.MaxDelaySeconds < retry.InitialDelaySeconds)
        {
            failures.Add("Children:Outbox:Retry:MaxDelaySeconds must be at least InitialDelaySeconds.");
        }

        if (retry.MaxElapsedSeconds < retry.AttemptTimeoutSeconds)
        {
            failures.Add("Children:Outbox:Retry:MaxElapsedSeconds must be at least AttemptTimeoutSeconds.");
        }

        if (string.IsNullOrWhiteSpace(retry.ConfigurationRevision))
        {
            failures.Add("Children:Outbox:Retry:ConfigurationRevision must be nonblank.");
        }

        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("SqlServer")))
        {
            failures.Add("ConnectionStrings:SqlServer is required.");
        }

        if (string.IsNullOrWhiteSpace(options.EventHubName)
            || !EventHubNamePattern.IsMatch(options.EventHubName))
        {
            failures.Add("Children:EventHubName must be a valid Event Hubs entity name.");
        }

        if (options.SeasonYear is < 1 or > 9999)
        {
            failures.Add("Children:SeasonYear must be between 1 and 9999.");
        }

        if (options.UseLocalTransports is null)
        {
            failures.Add("Children:UseLocalTransports must be explicitly configured.");
        }
        else if (!options.UseLocalTransports.Value
            && (string.IsNullOrWhiteSpace(options.EventHubsNamespace)
                || !NamespacePattern.IsMatch(options.EventHubsNamespace)))
        {
            failures.Add("Children:EventHubsNamespace must be a fully qualified Azure namespace in live mode.");
        }
        else if (options.UseLocalTransports.Value && !string.IsNullOrWhiteSpace(options.EventHubsNamespace))
        {
            failures.Add("Children:EventHubsNamespace must be unset in local transport mode.");
        }

        var replayValues = new[] { options.ReplayRequestId, options.ReplayFromUtc, options.ReplayReason };
        var replaySetCount = replayValues.Count(value => value is not null);
        if (replaySetCount is > 0 and < 3)
        {
            failures.Add("Children:ReplayRequestId, ReplayFromUtc, and ReplayReason must be configured together.");
        }
        else if (replaySetCount == 3)
        {
            if (!Guid.TryParse(options.ReplayRequestId, out _))
            {
                failures.Add("Children:ReplayRequestId must be a GUID.");
            }

            if (!DateTimeOffset.TryParse(
                    options.ReplayFromUtc,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,
                    out var replayFromUtc)
                || replayFromUtc.Offset != TimeSpan.Zero
                || !ExplicitUtcSuffix.IsMatch(options.ReplayFromUtc!))
            {
                failures.Add("Children:ReplayFromUtc must be a UTC instant.");
            }

            if (string.IsNullOrWhiteSpace(options.ReplayReason))
            {
                failures.Add("Children:ReplayReason must be nonblank.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
