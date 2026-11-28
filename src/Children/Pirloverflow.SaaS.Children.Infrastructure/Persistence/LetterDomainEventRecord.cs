namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class LetterDomainEventRecord
{
    public Guid DomainEventId { get; set; }

    public Guid LetterId { get; set; }

    public Guid RequestId { get; set; }

    public int StreamVersion { get; set; }

    public required string EventType { get; set; }

    public int SchemaVersion { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }

    public required string PayloadJson { get; set; }

    public string? TraceParent { get; set; }

    public string? TraceState { get; set; }
}
