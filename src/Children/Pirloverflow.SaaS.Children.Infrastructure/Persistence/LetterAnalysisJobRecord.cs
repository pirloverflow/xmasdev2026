namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class LetterAnalysisJobRecord
{
    public Guid DomainEventId { get; set; }

    public Guid LetterId { get; set; }

    public Guid PlannedIntegrationEventId { get; set; }

    public required string State { get; set; }

    public required string AnalysisRevision { get; set; }

    public int AttemptCount { get; set; }

    public DateTimeOffset? NextAttemptAtUtc { get; set; }

    public Guid? LeaseId { get; set; }

    public DateTimeOffset? LeaseUntilUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public string? LastErrorCode { get; set; }

    public DateTimeOffset? CompletedAtUtc { get; set; }

    public string? DiscardReason { get; set; }
}
