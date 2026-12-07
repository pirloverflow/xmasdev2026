using Muflone;
using Muflone.Core;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.UnitTests.Domain;

public sealed class LetterTests
{
    [Fact]
    public void Register_preserves_submission_and_raises_one_registration_event()
    {
        var letterId = NewLetterId();
        var requestId = Guid.NewGuid();
        var childReference = Guid.NewGuid();
        var submittedAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        const string childName = " Ada ";
        const string childEmail = "ada@example.test";
        const string originalText = " Dear Santa ";

        var letter = Letter.Register(
            letterId,
            requestId,
            childReference,
            childName,
            childEmail,
            originalText,
            submittedAt);

        Assert.Equal(letterId, letter.LetterId);
        Assert.Equal(requestId, letter.RequestId);
        Assert.Equal(childReference, letter.ChildReference);
        Assert.Equal(childName, letter.ChildName);
        Assert.Equal(childEmail, letter.ChildEmail);
        Assert.Equal(originalText, letter.OriginalText);
        Assert.Equal(submittedAt, letter.SubmittedAtUtc);
        Assert.Equal(1, letter.Version);
        var registered = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));
        Assert.Equal(letterId, registered.LetterId);
        Assert.Equal(requestId, registered.RequestId);
    }

    [Theory]
    [InlineData(" ", "ada@example.test", "text")]
    [InlineData("Ada", "invalid-email", "text")]
    [InlineData("Ada", "ada@example.test", " ")]
    public void Register_rejects_invalid_submission_data(string name, string email, string text)
    {
        Assert.Throws<ArgumentException>(() => Letter.Register(
            NewLetterId(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            email,
            text,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Rehydrate_restores_the_letter_from_its_registration_event()
    {
        var registered = new LetterRegistered(
            Guid.NewGuid(),
            Guid.NewGuid(),
            NewLetterId(),
            "Ada",
            "ada@example.test",
            "A letter",
            DateTimeOffset.UtcNow,
            1);

        var letter = Letter.Rehydrate([registered]);

        Assert.Equal(registered.LetterId, letter.LetterId);
        Assert.Equal(registered.RequestId, letter.RequestId);
        Assert.Equal(registered.ChildReference, letter.ChildReference);
        Assert.Equal(registered.OriginalText, letter.OriginalText);
        Assert.Empty(((IAggregate)letter).GetUncommittedEvents());
    }

    private static LetterId NewLetterId() => new(Guid.NewGuid().ToString("D"));
}
