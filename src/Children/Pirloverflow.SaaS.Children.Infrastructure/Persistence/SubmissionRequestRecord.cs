namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class SubmissionRequestRecord
{
    public Guid RequestId { get; set; }

    public Guid LetterId { get; set; }

    public string? RequestBodyHash { get; set; }

    public int ContractVersion { get; set; } = 1;
}
