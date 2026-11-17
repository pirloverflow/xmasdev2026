namespace Pirloverflow.SaaS.Children.Contracts;

public sealed record SubmissionProblem
{
    public required string Type { get; init; }

    public required string Title { get; init; }

    public required int Status { get; init; }

    public required string Code { get; init; }

    public required string TraceId { get; init; }

    public required string Outcome { get; init; }

    public string? Detail { get; init; }

    public Dictionary<string, string[]>? Errors { get; init; }

    public Guid? RequestId { get; init; }
}
