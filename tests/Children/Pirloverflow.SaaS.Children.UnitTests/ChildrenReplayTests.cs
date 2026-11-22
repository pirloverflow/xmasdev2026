using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.UnitTests;

public sealed class ChildrenReplayTests
{
    [Fact]
    public void Retry_cycle_uses_eight_claims_and_a_900_second_window_by_default()
    {
        var retry = new ChildrenOptions.RetryOptions();
        var start = DateTimeOffset.Parse("2026-11-17T10:00:00Z");

        Assert.Equal(8, retry.MaxAttempts);
        Assert.Equal(900, retry.MaxElapsedSeconds);
        Assert.Equal(start.AddSeconds(5), ChildrenOutboxPolicy.RetryAt(start, 1, retry));
        Assert.Equal(start.AddSeconds(10), ChildrenOutboxPolicy.RetryAt(start, 2, retry));
        Assert.Equal(start.AddSeconds(60), ChildrenOutboxPolicy.RetryAt(start, 8, retry));
        Assert.Equal(
            TimeSpan.FromSeconds(10),
            ChildrenOutboxPolicy.AttemptTimeout(start, start.AddSeconds(10), retry));
        Assert.Equal(
            TimeSpan.FromSeconds(30),
            ChildrenOutboxPolicy.AttemptTimeout(start, start.AddMinutes(1), retry));
        Assert.True(ChildrenOutboxPolicy.IsExhausted(8, start, start.AddSeconds(900), null, retry));
        Assert.True(ChildrenOutboxPolicy.IsExhausted(1, start.AddSeconds(900), start.AddSeconds(900), null, retry));
        Assert.True(ChildrenOutboxPolicy.IsExhausted(1, start, start.AddSeconds(900), start.AddSeconds(900), retry));
    }

    [Fact]
    public void Replay_cycle_is_assigned_once_and_preserves_lifetime_attempts_and_event_identity()
    {
        var eventId = Guid.NewGuid();
        var now = DateTimeOffset.Parse("2026-11-17T10:00:00Z");
        var delivery = new OutboxDeliveryRecord
        {
            EventId = eventId,
            State = "Sent",
            AttemptNumber = 11,
            AttemptCount = 11,
            RetryCycle = 2,
            CycleAttemptCount = 8,
            CycleStartedAtUtc = now.AddMinutes(-10),
            CycleDeadlineUtc = now.AddMinutes(5),
            RetryPolicySnapshot = "previous",
            PublishedAtUtc = now.AddMinutes(-1),
            NextAttemptAtUtc = null
        };
        var item = new ChildrenReplayItemRecord
        {
            RequestId = Guid.NewGuid(),
            EventId = eventId,
            State = "Pending"
        };

        Assert.True(ChildrenReplayCycleAssignment.TryAssign(item, delivery, now));
        Assert.Equal(3, delivery.RetryCycle);
        Assert.Equal(0, delivery.CycleAttemptCount);
        Assert.Null(delivery.CycleStartedAtUtc);
        Assert.Null(delivery.CycleDeadlineUtc);
        Assert.Null(delivery.RetryPolicySnapshot);
        Assert.Equal(11, delivery.AttemptNumber);
        Assert.Equal(11, delivery.AttemptCount);
        Assert.Equal(eventId, delivery.EventId);
        Assert.Equal(eventId, item.EventId);
        Assert.Equal(3, item.AssignedRetryCycle);
        Assert.Equal("Queued", item.State);

        Assert.False(ChildrenReplayCycleAssignment.TryAssign(item, delivery, now.AddMinutes(1)));
        Assert.Equal(3, delivery.RetryCycle);
        Assert.Equal(11, delivery.AttemptNumber);
    }

    [Fact]
    public void Replay_cannot_assign_invalid_work()
    {
        var delivery = new OutboxDeliveryRecord
        {
            EventId = Guid.NewGuid(),
            State = "NeedsAttention",
            RetryCycle = 1,
            AttemptNumber = 8,
            AttemptCount = 8,
            FailureClass = "InvalidWork",
            NextAttemptAtUtc = null
        };
        var item = new ChildrenReplayItemRecord
        {
            RequestId = Guid.NewGuid(),
            EventId = delivery.EventId,
            State = "Pending"
        };

        Assert.False(ChildrenReplayCycleAssignment.TryAssign(item, delivery, DateTimeOffset.UtcNow));
        Assert.Null(item.AssignedRetryCycle);
        Assert.Equal("NeedsAttention", delivery.State);
        Assert.Equal(1, delivery.RetryCycle);
        Assert.Equal(8, delivery.AttemptNumber);
    }

    [Fact]
    public void Event_body_identity_is_checked_without_rewriting_original_bytes()
    {
        var eventId = Guid.NewGuid();
        var letterId = Guid.NewGuid();
        var body = System.Text.Encoding.UTF8.GetBytes(
            $"{{\"id\":\"{eventId:D}\",\"source\":\"urn:pirloverflow:saas:children\",\"type\":\"children.letter-submitted.v2\",\"time\":\"2026-11-17T10:00:00+00:00\",\"data\":{{\"letterId\":\"{letterId:D}\"}}}}");
        var integrationEvent = new IntegrationEventRecord
        {
            EventId = eventId,
            LetterId = letterId,
            RequestId = Guid.NewGuid(),
            EventType = "children.letter-submitted.v2",
            OccurredAtUtc = DateTimeOffset.Parse("2026-11-17T10:00:00Z"),
            PayloadJson = System.Text.Encoding.UTF8.GetString(body)
        };

        Assert.True(ChildrenEventPayloadValidator.IsValid(integrationEvent));
        Assert.Equal(body, integrationEvent.PayloadUtf8);

        integrationEvent.EventId = Guid.NewGuid();
        Assert.False(ChildrenEventPayloadValidator.IsValid(integrationEvent));
        Assert.Equal(body, integrationEvent.PayloadUtf8);
    }

    [Fact]
    public void Replay_intent_hash_normalizes_utc_reason_and_target_and_detects_conflicts()
    {
        var requestId = Guid.NewGuid();
        var first = ChildrenReplayIntent.FromOptions(
            new ChildrenOptions
            {
                ReplayRequestId = requestId.ToString(),
                ReplayFromUtc = "2026-11-17T10:00:00Z",
                ReplayReason = "  isolated broker recovery  "
            },
            "LOCAL-EVENTHUBS",
            "Children-Letters");
        var same = ChildrenReplayIntent.FromOptions(
            new ChildrenOptions
            {
                ReplayRequestId = requestId.ToString(),
                ReplayFromUtc = "2026-11-17T10:00:00+00:00",
                ReplayReason = "isolated broker recovery"
            },
            "local-eventhubs",
            "children-letters");
        var changed = ChildrenReplayIntent.FromOptions(
            new ChildrenOptions
            {
                ReplayRequestId = requestId.ToString(),
                ReplayFromUtc = "2026-11-17T10:00:01Z",
                ReplayReason = "isolated broker recovery"
            },
            "local-eventhubs",
            "children-letters");

        var persisted = new ChildrenReplayRequestRecord
        {
            RequestId = first.RequestId,
            RequestHash = first.RequestHash,
            ProducerNamespace = first.ProducerNamespace,
            EventHubName = first.EventHubName,
            FromUtc = first.FromUtc,
            Reason = first.Reason,
            CapturedAtUtc = first.FromUtc,
            State = "Running"
        };

        Assert.Equal(first.RequestHash, same.RequestHash);
        Assert.True(same.MatchesRequest(persisted));
        Assert.True(same.MatchesTarget(persisted));
        Assert.False(changed.MatchesRequest(persisted));
        var changedTarget = new ChildrenReplayRequestRecord
        {
            RequestId = persisted.RequestId,
            RequestHash = persisted.RequestHash,
            ProducerNamespace = persisted.ProducerNamespace,
            EventHubName = "another-hub",
            FromUtc = persisted.FromUtc,
            Reason = persisted.Reason,
            CapturedAtUtc = persisted.CapturedAtUtc,
            State = persisted.State
        };
        Assert.Equal("children_replay_request_conflict", changed.MatchOutcome(persisted));
        Assert.Equal("children_replay_target_mismatch", first.MatchOutcome(changedTarget));
        changedTarget.State = "Completed";
        Assert.Equal("children_replay_request_conflict", first.MatchOutcome(changedTarget));
    }
}
