namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class ChildrenOutboxAttemptRecord
{
    public Guid AttemptId { get; set; }

    public Guid EventId { get; set; }

    public int AttemptNumber { get; set; }

    public int RetryCycle { get; set; }

    public DateTimeOffset StartedAtUtc { get; set; }

    public DateTimeOffset EndedAtUtc { get; set; }

    public required string Outcome { get; set; }

    public string? FailureClass { get; set; }

    public string? SafeFailureCode { get; set; }

    public string? ConfigurationRevision { get; set; }
}
