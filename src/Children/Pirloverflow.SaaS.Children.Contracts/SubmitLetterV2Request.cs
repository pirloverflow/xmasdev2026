namespace Pirloverflow.SaaS.Children.Contracts;

public sealed record SubmitLetterV2Request
{
    public required string ChildName { get; init; }

    public required string ChildEmail { get; init; }

    public required string OriginalText { get; init; }

    public required IReadOnlyList<RegisteredWishV2Request> Wishes { get; init; }
}

public sealed record RegisteredWishV2Request
{
    public required string OriginalText { get; init; }

    public string? OriginalQuantityText { get; init; }
}
