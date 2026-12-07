using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class WishEvidenceValidatorTests
{
    [Fact]
    public void Accepts_distinct_ordered_verbatim_occurrences_and_quantities()
    {
        var wishes = new[]
        {
            new AnalyzedWish("due trenini", "due"),
            new AnalyzedWish("un libro", "un"),
            new AnalyzedWish("un libro", null)
        };

        Assert.True(WishEvidenceValidator.IsValid(
            "Vorrei due trenini, un libro e un libro.", wishes));
        Assert.True(WishEvidenceValidator.IsValid("Nessun desiderio.", []));
    }

    [Theory]
    [MemberData(nameof(InvalidEvidence))]
    public void Rejects_invented_out_of_order_or_invalid_evidence(string text, AnalyzedWish[] wishes)
    {
        Assert.False(WishEvidenceValidator.IsValid(text, wishes));
    }

    public static IEnumerable<object[]> InvalidEvidence()
    {
        yield return ["un libro", new[] { new AnalyzedWish("trenino", null) }];
        yield return ["un libro", new[] { new AnalyzedWish("un libro", null), new AnalyzedWish("un libro", null) }];
        yield return ["libro e treno", new[] { new AnalyzedWish("treno", null), new AnalyzedWish("libro", null) }];
        yield return ["due libri e tre treni", new[] { new AnalyzedWish("due libri", "tre") }];
        yield return ["un libro", new[] { new AnalyzedWish("un libro", " ") }];
        yield return ["un libro", new[] { new AnalyzedWish(" ", null) }];
        yield return ["abcdef", new[] { new AnalyzedWish("abcde", null), new AnalyzedWish("cdef", null) }];
        yield return ["un Libro", new[] { new AnalyzedWish("un libro", null) }];
    }
}
