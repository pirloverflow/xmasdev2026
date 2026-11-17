using Pirloverflow.SaaS.Children.Domain;

namespace Pirloverflow.SaaS.Children.UnitTests;

public sealed class LetterRegistrationTests
{
    [Fact]
    public void Registration_assigns_stable_per_request_identifiers_and_preserves_quantity_text()
    {
        var requestId = Guid.NewGuid();
        var first = Letter.Register(
            requestId,
            2026,
            "Synthetic",
            "child@example.invalid",
            "Original letter",
            [("first wish", "not a number"), ("first wish", null)]);

        Assert.NotEqual(Guid.Empty, first.LetterId);
        Assert.NotEqual(Guid.Empty, first.ChildReference);
        Assert.Equal(requestId, first.RequestId);
        Assert.Equal(2, first.Wishes.Count);
        Assert.NotEqual(first.Wishes[0].WishId, first.Wishes[1].WishId);
        Assert.Equal([1, 2], first.Wishes.Select(wish => wish.Ordinal));
        Assert.Equal("not a number", first.Wishes[0].OriginalQuantityText);
        Assert.Null(first.Wishes[1].OriginalQuantityText);
    }

    [Fact]
    public void Registration_requires_at_least_one_declared_wish()
    {
        Assert.Throws<ArgumentException>(() => Letter.Register(
            Guid.NewGuid(),
            2026,
            "Synthetic",
            "child@example.invalid",
            "Original letter",
            []));
    }
}
