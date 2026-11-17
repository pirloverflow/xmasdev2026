using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public static class ChildrenReplayCycleAssignment
{
    public static bool TryAssign(
        ChildrenReplayItemRecord item,
        OutboxDeliveryRecord delivery,
        DateTimeOffset nowUtc)
    {
        if (item.State != "Pending"
            || item.AssignedRetryCycle.HasValue
            || delivery.State == "Leased"
            || delivery.FailureClass == "InvalidWork")
        {
            return false;
        }

        delivery.RetryCycle = checked(delivery.RetryCycle + 1);
        delivery.CycleAttemptCount = 0;
        delivery.CycleStartedAtUtc = null;
        delivery.CycleDeadlineUtc = null;
        delivery.RetryPolicySnapshot = null;
        delivery.FailureClass = null;
        delivery.FailureConfigurationRevision = null;
        delivery.NextAttemptAtUtc = nowUtc;
        delivery.LastErrorCode = null;
        delivery.PublishedAtUtc = null;
        delivery.State = "Pending";
        delivery.LeaseId = null;
        delivery.LeaseUntilUtc = null;
        delivery.ActiveAttemptId = null;
        delivery.ActiveAttemptStartedAtUtc = null;
        item.AssignedRetryCycle = delivery.RetryCycle;
        item.State = "Queued";
        item.LastSafeErrorCode = null;
        return true;
    }
}
