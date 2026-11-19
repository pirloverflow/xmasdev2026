using Muflone;
using Muflone.Core;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.UnitTests.Domain;

public sealed class LetterTests
{
    [Fact]
    public void Submit_preserves_original_values_and_registers_one_event()
    {
        var submittedAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        const string childName = "  Zoë 雪  ";
        const string childEmail = "synthetic@example.test";
        const string text = "  Caro Babbo Natale,\r\n雪だるま  ";

        var letter = Letter.Submit(
            NewLetterId(),
            childName,
            childEmail,
            text,
            submittedAt);

        Assert.Equal(childName, letter.ChildName);
        Assert.Equal(childEmail, letter.ChildEmail);
        Assert.Equal(text, letter.OriginalText);
        Assert.Equal(submittedAt, letter.SubmittedAtUtc);
        Assert.Equal(1, letter.Version);
        Assert.IsType<LetterSubmitted>(Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));
    }

    [Theory]
    [InlineData(" ", "synthetic@example.test", "text")]
    [InlineData("name", "not-an-email", "text")]
    [InlineData("name", "synthetic@example.test", "\t")]
    public void Submit_rejects_invalid_invariants(string name, string email, string text)
    {
        Assert.Throws<ArgumentException>(() =>
            Letter.Submit(NewLetterId(), name, email, text, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Rehydrate_restores_snapshot_without_pending_events_or_version_increment()
    {
        var snapshot = new LetterSnapshot(
            NewLetterId(),
            "  Zoë  ",
            "synthetic@example.test",
            "  Original text  ",
            new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero),
            1);

        var letter = Letter.Rehydrate(snapshot);

        Assert.Equal(snapshot.LetterId, letter.LetterId);
        Assert.Equal(snapshot.ChildName, letter.ChildName);
        Assert.Equal(snapshot.ChildEmail, letter.ChildEmail);
        Assert.Equal(snapshot.OriginalText, letter.OriginalText);
        Assert.Equal(snapshot.SubmittedAtUtc, letter.SubmittedAtUtc);
        Assert.Equal(1, letter.Version);
        Assert.Empty(((IAggregate)letter).GetUncommittedEvents());
    }

    [Fact]
    public void Rehydrate_rejects_unsupported_snapshot_version()
    {
        var snapshot = new LetterSnapshot(
            NewLetterId(),
            "Name",
            "synthetic@example.test",
            "Text",
            DateTimeOffset.UtcNow,
            2);

        Assert.Throws<ArgumentException>(() => Letter.Rehydrate(snapshot));
    }

    private static LetterId NewLetterId() => new(Guid.NewGuid().ToString("D"));
}
