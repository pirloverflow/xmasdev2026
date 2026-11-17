namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class ChildrenReplayRequestRecord
{
    public Guid RequestId { get; set; }

    public required string RequestHash { get; set; }

    public required string ProducerNamespace { get; set; }

    public required string EventHubName { get; set; }

    public DateTimeOffset FromUtc { get; set; }

    public required string Reason { get; set; }

    public DateTimeOffset CapturedAtUtc { get; set; }

    public required string State { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public ICollection<ChildrenReplayItemRecord> Items { get; set; } = new List<ChildrenReplayItemRecord>();
}

public sealed class ChildrenReplayItemRecord
{
    public Guid RequestId { get; set; }

    public Guid EventId { get; set; }

    public int? AssignedRetryCycle { get; set; }

    public required string State { get; set; }

    public string? LastSafeErrorCode { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
