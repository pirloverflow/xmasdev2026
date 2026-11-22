using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class IntegrationEventRecord
{
    public Guid EventId { get; set; }

    public Guid LetterId { get; set; }

    public Guid RequestId { get; set; }

    public required string EventType { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }

    public required string PayloadJson { get; set; }

    [NotMapped]
    public byte[] PayloadUtf8 => Encoding.UTF8.GetBytes(PayloadJson);

    public string? TraceParent { get; set; }

    public string? TraceState { get; set; }
}
