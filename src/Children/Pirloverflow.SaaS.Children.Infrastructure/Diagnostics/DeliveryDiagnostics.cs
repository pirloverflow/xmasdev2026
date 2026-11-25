using System.Diagnostics;
using Pirloverflow.SaaS.Children.Application.Diagnostics;

namespace Pirloverflow.SaaS.Children.Infrastructure.Diagnostics;

public static class DeliveryDiagnostics
{
    private static readonly ActivitySource Source = new(SubmissionDiagnostics.ActivitySourceName);

    public static Activity? StartCommit(Guid requestId, Guid letterId, Guid eventId)
    {
        var activity = Source.StartActivity("children.database.commit");
        activity?.SetTag("children.request_id", requestId.ToString("D"));
        activity?.SetTag("children.letter_id", letterId.ToString("D"));
        activity?.SetTag("children.event_id", eventId.ToString("D"));
        return activity;
    }

    public static Activity? StartCesReadinessCheck() =>
        Source.StartActivity("children.ces.readiness");

    public static void RecordCesReadiness(Activity? activity, bool ready) =>
        activity?.SetTag("children.ces.readiness", ready ? "ready" : "not_ready");

    public static void RecordCommitOutcome(Activity? activity, string outcome) =>
        activity?.SetTag("children.commit.outcome", outcome);
}
