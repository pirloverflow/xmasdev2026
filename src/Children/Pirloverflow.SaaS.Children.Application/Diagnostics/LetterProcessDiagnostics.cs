using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Pirloverflow.SaaS.Children.Application.Diagnostics;

public enum LetterProcessStage
{
    Registration,
    Analysis,
    Integration,
    Forwarding
}

public static class LetterProcessDiagnostics
{
    public const string ActivitySourceName = "Pirloverflow.SaaS.Children.LetterProcess";
    public const string MeterName = "Pirloverflow.SaaS.Children.LetterProcess";

    private static readonly ActivitySource ActivitySource = new(ActivitySourceName);
    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> StageCounter = Meter.CreateCounter<long>("children.letter.process");

    public static Activity? Start(
        LetterProcessStage stage,
        Guid? requestId = null,
        Guid? letterId = null,
        Guid? eventId = null,
        string? revision = null)
    {
        var activity = ActivitySource.StartActivity($"children.letter.{stage.ToString().ToLowerInvariant()}");
        activity?.SetTag("children.stage", stage.ToString().ToLowerInvariant());
        SetIdentifier(activity, "children.request_id", requestId);
        SetIdentifier(activity, "children.letter_id", letterId);
        SetIdentifier(activity, "children.event_id", eventId);
        if (revision is not null)
        {
            activity?.SetTag("children.analysis.revision", revision);
        }

        return activity;
    }

    public static void RecordOutcome(LetterProcessStage stage, string outcome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outcome);
        StageCounter.Add(1,
            new KeyValuePair<string, object?>("stage", stage.ToString().ToLowerInvariant()),
            new KeyValuePair<string, object?>("outcome", outcome));
    }

    public static void RecordSafeError(Activity? activity, string safeErrorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(safeErrorCode);
        if (safeErrorCode.Length > 64
            || safeErrorCode.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '.' and not '_' and not '-'))
        {
            throw new ArgumentException("The error code is not safe for diagnostics.", nameof(safeErrorCode));
        }

        activity?.SetTag("children.safe_error_code", safeErrorCode);
    }

    private static void SetIdentifier(Activity? activity, string name, Guid? identifier)
    {
        if (identifier is { } value)
        {
            activity?.SetTag(name, value.ToString("D"));
        }
    }
}
