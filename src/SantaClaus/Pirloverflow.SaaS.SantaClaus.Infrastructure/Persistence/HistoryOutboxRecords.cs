namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

public sealed class SantaClausHistoryRecord
{
    public Guid HistoryId { get; set; }

    public Guid LetterId { get; set; }

    public Guid? WishId { get; set; }

    public required string OccurrenceType { get; set; }

    public string? PriorOutcome { get; set; }

    public string? NewOutcome { get; set; }

    public required string Authority { get; set; }

    public string? Reason { get; set; }

    public Guid? CausationId { get; set; }

    public Guid? SourceEventId { get; set; }

    public long CommittedCaseVersion { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }
}

public sealed class SantaClausOutboxRecord
{
    public Guid EventId { get; set; }

    public Guid LetterId { get; set; }

    public Guid? WishId { get; set; }

    public Guid? BusinessCausationId { get; set; }

    public required string EventType { get; set; }

    public required string Destination { get; set; }

    public required byte[] BodyUtf8 { get; set; }

    public string? TraceParent { get; set; }

    public string? TraceState { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public long CommittedCaseVersion { get; set; }

    public string State { get; set; } = "Pending";

    public Guid? LeaseToken { get; set; }

    public DateTimeOffset? LeaseUntilUtc { get; set; }

    public DateTimeOffset? NextAttemptAtUtc { get; set; }

    public string? LastSafeErrorCode { get; set; }

    public int AttemptNumber { get; set; }

    public int RetryCycle { get; set; } = 1;

    public int CycleAttemptCount { get; set; }

    public DateTimeOffset? CycleStartedAtUtc { get; set; }

    public DateTimeOffset? CycleDeadlineUtc { get; set; }

    public string? RetryPolicySnapshot { get; set; }

    public string? FailureClass { get; set; }

    public string? FailureConfigurationRevision { get; set; }
}

public sealed class SantaClausDeliveryAttemptRecord
{
    public Guid AttemptId { get; set; }

    public Guid EventId { get; set; }

    public int RetryCycle { get; set; }

    public int AttemptNumber { get; set; }

    public DateTimeOffset StartedAtUtc { get; set; }

    public DateTimeOffset? EndedAtUtc { get; set; }

    public required string Outcome { get; set; }

    public string? SafeFailureCode { get; set; }

    public string? PolicySnapshot { get; set; }

    public string? FailureClass { get; set; }

    public string? FailureConfigurationRevision { get; set; }
}
