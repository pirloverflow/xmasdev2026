namespace Pirloverflow.SaaS.SantaClaus.Domain;

public sealed record RegisteredWish(
    WishId Id,
    int Ordinal,
    string OriginalText,
    string? OriginalQuantityText,
    WishReviewState ReviewState,
    WishDecisionState DecisionState);

public enum WishReviewState
{
    PendingEvaluation,
    NeedsReview,
    ReadyForSanta,
    ClarificationPending
}

public enum WishDecisionState
{
    Pending,
    Approved,
    ApprovedAlternative,
    Rejected,
    ClarificationRequested,
    Deferred,
    NotFulfilledCutoff
}
