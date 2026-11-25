using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;

namespace Pirloverflow.SaaS.Children.Application.Diagnostics;

public static class SubmissionDiagnostics
{
    public const string ActivitySourceName = "Pirloverflow.SaaS.Children.WebApi";

    private static readonly ActivitySource Source = new(ActivitySourceName);

    public static Activity? StartSubmission(Guid requestId)
    {
        var activity = Source.StartActivity("children.letter.submit");
        activity?.SetTag("children.request_id", requestId.ToString("D"));
        return activity;
    }

    public static SubmissionResult Complete(
        Activity? activity,
        SubmissionResult result,
        ILogger? logger = null)
    {
        activity?.SetTag("children.submission.outcome", result.Kind.ToString());
        if (result.LetterId is { } letterId)
        {
            activity?.SetTag("children.letter_id", letterId.Value);
        }

        if (result.EventId is { } eventId)
        {
            activity?.SetTag("children.event_id", eventId.ToString("D"));
        }

        logger?.LogInformation(
            "Children letter submission completed with outcome {Outcome}. RequestId {RequestId}; LetterId {LetterId}; EventId {EventId}.",
            result.Kind,
            result.RequestId,
            result.LetterId?.Value,
            result.EventId);
        return result;
    }

}
