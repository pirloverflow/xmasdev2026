using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class LetterEventSizeValidatorTests
{
    [Fact]
    public void Allows_a_valid_synthetic_fact()
    {
        new LetterEventSizeValidator().Validate(NewLetter("Un libro 📚"), Guid.NewGuid());
    }

    [Fact]
    public void Rejects_oversized_serialized_fact_before_repository_save()
    {
        var letter = NewLetter(new string('é', 110_000));
        Assert.Throws<LetterEventTooLargeException>(() =>
            new LetterEventSizeValidator().Validate(letter, Guid.NewGuid()));
    }

    private static Letter NewLetter(string text) => Letter.Register(
        new LetterId(Guid.NewGuid().ToString("D")), Guid.NewGuid(), Guid.NewGuid(),
        "Ada", "ada@example.test", text, DateTimeOffset.UtcNow);
}
