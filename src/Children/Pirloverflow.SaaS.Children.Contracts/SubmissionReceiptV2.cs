namespace Pirloverflow.SaaS.Children.Contracts;

public sealed record SubmissionReceiptV2(
    Guid RequestId,
    Guid LetterId,
    Guid ChildReference,
    DateTimeOffset SubmittedAtUtc,
    IReadOnlyList<RegisteredWishReceiptV2> Wishes);

public sealed record RegisteredWishReceiptV2(Guid WishId, int Ordinal);
