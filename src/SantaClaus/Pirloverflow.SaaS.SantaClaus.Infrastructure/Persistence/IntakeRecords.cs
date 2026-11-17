namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

public sealed class SantaClausLetterRecord
{
    public Guid LetterId { get; set; }

    public Guid ChildReference { get; set; }

    public int SeasonYear { get; set; }

    public required string ChildName { get; set; }

    public required string ChildEmail { get; set; }

    public required string OriginalText { get; set; }

    public DateTimeOffset SubmittedAtUtc { get; set; }

    public DateTimeOffset ReceivedAtUtc { get; set; }

    public required string Source { get; set; }

    public Guid SourceEventId { get; set; }

    public Guid SourceRequestId { get; set; }

    public required string RegistrationHash { get; set; }

    public int RegistrationVersion { get; set; }

    public int InputRevision { get; set; }

    public int AggregateVersion { get; set; }

    public long CaseVersion { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public string IntakeState { get; set; } = "Registered";

    public string EvaluationState { get; set; } = "Pending";
}

public sealed class SantaClausWishRecord
{
    public Guid WishId { get; set; }

    public Guid LetterId { get; set; }

    public int Ordinal { get; set; }

    public required string OriginalText { get; set; }

    public string? OriginalQuantityText { get; set; }

    public string ReviewState { get; set; } = "PendingEvaluation";

    public string DecisionState { get; set; } = "Pending";

    public Guid? ActiveDecisionId { get; set; }

    public Guid? AcceptedEvaluationId { get; set; }

    public string? InterpretedGift { get; set; }

    public int? NormalizedQuantity { get; set; }
}

public sealed class SantaClausInboxRecord
{
    public required string Source { get; set; }

    public Guid EventId { get; set; }

    public required string EventType { get; set; }

    public required string PayloadHash { get; set; }

    public Guid LetterId { get; set; }

    public required string Transport { get; set; }

    public DateTimeOffset ReceivedAtUtc { get; set; }

    public DateTimeOffset? AppliedAtUtc { get; set; }

    public string? Namespace { get; set; }

    public string? Entity { get; set; }

    public string? PartitionId { get; set; }

    public long? SequenceNumber { get; set; }
}

public sealed class SantaClausQuarantineRecord
{
    public Guid QuarantineId { get; set; }

    public string? Namespace { get; set; }

    public string? Entity { get; set; }

    public string? PartitionId { get; set; }

    public long? SequenceNumber { get; set; }

    public required byte[] OriginalBytes { get; set; }

    public string? MetadataJson { get; set; }

    public required string PayloadHash { get; set; }

    public required string SafeErrorCode { get; set; }

    public string Status { get; set; } = "Open";

    public DateTimeOffset FirstSeenAtUtc { get; set; }

    public string ResolutionHistoryJson { get; set; } = "[]";
}

public sealed class SantaClausEvaluationJobRecord
{
    public Guid JobId { get; set; }

    public Guid LetterId { get; set; }

    public int InputRevision { get; set; }

    public string Status { get; set; } = "Pending";

    public int AttemptNumber { get; set; }

    public DateTimeOffset? NextAttemptAtUtc { get; set; }

    public Guid? LeaseToken { get; set; }

    public DateTimeOffset? LeaseUntilUtc { get; set; }

    public string? LastSafeErrorCode { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public int RetryCycle { get; set; } = 1;

    public int CycleAttemptCount { get; set; }

    public DateTimeOffset? CycleStartedAtUtc { get; set; }

    public DateTimeOffset? CycleDeadlineUtc { get; set; }

    public string? RetryPolicySnapshot { get; set; }

    public string? FailureClass { get; set; }

    public string? FailureConfigurationRevision { get; set; }
}
