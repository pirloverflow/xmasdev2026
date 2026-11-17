using Pirloverflow.SaaS.SantaClaus.Domain;

namespace Pirloverflow.SaaS.SantaClaus.UnitTests.Intake;

public sealed class LetterCaseTests
{
    [Fact]
    public void Registration_preserves_source_identities_originals_and_independent_wish_states()
    {
        var letterId = new LetterId(Guid.NewGuid());
        var childReference = new ChildReference(Guid.NewGuid());
        var firstWishId = new WishId(Guid.NewGuid());
        var secondWishId = new WishId(Guid.NewGuid());
        var wishes = new[]
        {
            new RegisteredWish(
                firstWishId, 1, "A train", "not a number", WishReviewState.NeedsReview, WishDecisionState.Pending),
            new RegisteredWish(
                secondWishId, 2, "A train", null, WishReviewState.ReadyForSanta, WishDecisionState.Deferred)
        };
        var submittedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
        var receivedAtUtc = DateTimeOffset.UtcNow;

        var letterCase = LetterCase.Register(
            letterId,
            childReference,
            2026,
            "Synthetic",
            "child@example.invalid",
            "Original letter",
            submittedAtUtc,
            receivedAtUtc,
            wishes);

        Assert.Equal(letterId, letterCase.LetterId);
        Assert.Equal(childReference, letterCase.ChildReference);
        Assert.Equal("Original letter", letterCase.OriginalText);
        Assert.Equal(submittedAtUtc, letterCase.SubmittedAtUtc);
        Assert.Equal(receivedAtUtc, letterCase.ReceivedAtUtc);
        Assert.Collection(
            letterCase.Wishes,
            wish =>
            {
                Assert.Equal(firstWishId, wish.Id);
                Assert.Equal("not a number", wish.OriginalQuantityText);
                Assert.Equal(WishReviewState.NeedsReview, wish.ReviewState);
                Assert.Equal(WishDecisionState.Pending, wish.DecisionState);
            },
            wish =>
            {
                Assert.Equal(secondWishId, wish.Id);
                Assert.Null(wish.OriginalQuantityText);
                Assert.Equal(WishReviewState.ReadyForSanta, wish.ReviewState);
                Assert.Equal(WishDecisionState.Deferred, wish.DecisionState);
            });
    }

    [Fact]
    public void Restore_preserves_the_persisted_aggregate_version_without_registering_again()
    {
        var letterId = new LetterId(Guid.NewGuid());
        var childReference = new ChildReference(Guid.NewGuid());
        var wishId = new WishId(Guid.NewGuid());
        var wish = new RegisteredWish(
            wishId, 1, "A train", null, WishReviewState.PendingEvaluation, WishDecisionState.Pending);

        var restored = LetterCase.Restore(
            letterId,
            7,
            childReference,
            2026,
            "Synthetic",
            "child@example.invalid",
            "Original letter",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow,
            [wish]);

        Assert.Equal(7, restored.Version);
        Assert.Equal(letterId, restored.LetterId);
        Assert.Equal(wish, Assert.Single(restored.Wishes));
    }
}
