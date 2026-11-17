namespace Pirloverflow.SaaS.Children.Contracts;

public sealed record SubmitLetterRequest
{
    public required string ChildName { get; init; }

    public required string ChildEmail { get; init; }

    public required string Text { get; init; }
}
