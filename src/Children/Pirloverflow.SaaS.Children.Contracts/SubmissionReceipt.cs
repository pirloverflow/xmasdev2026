namespace Pirloverflow.SaaS.Children.Contracts;

public sealed record SubmissionReceipt(
    Guid RequestId,
    Guid LetterId,
    DateTimeOffset SubmittedAt)
{
    public const string SubmittedStatus = "submitted";

    public string Status => SubmittedStatus;
}
