namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class OutboxDeliveryRecord
{
    public Guid EventId { get; set; }

    public required string State { get; set; }

    public long AttemptCount { get; set; }

    public int AttemptNumber { get; set; }

    public int RetryCycle { get; set; } = 1;

    public int CycleAttemptCount { get; set; }

    public DateTimeOffset? CycleStartedAtUtc { get; set; }

    public DateTimeOffset? CycleDeadlineUtc { get; set; }

    public string? RetryPolicySnapshot { get; set; }

    public string? FailureClass { get; set; }

    public string? FailureConfigurationRevision { get; set; }

    public DateTimeOffset? NextAttemptAtUtc { get; set; }

    public Guid? LeaseId { get; set; }

    public DateTimeOffset? LeaseUntilUtc { get; set; }

    public Guid? ActiveAttemptId { get; set; }

    public DateTimeOffset? ActiveAttemptStartedAtUtc { get; set; }

    public DateTimeOffset? PublishedAtUtc { get; set; }

    public string? LastErrorCode { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
