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

    [Fact]
    public void Register_preserves_originals_and_records_one_complete_event_without_wishes()
    {
        var requestId = Guid.NewGuid();
        var childReference = Guid.NewGuid();
        var submittedAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        const string childName = "  Zoë 雪  ";
        const string childEmail = "synthetic@example.test";
        const string text = "  Caro Babbo Natale,\r\n雪だるま  ";

        var letter = Letter.Register(
            NewLetterId(),
            requestId,
            childReference,
            2026,
            childName,
            childEmail,
            text,
            submittedAt);

        Assert.Equal(childName, letter.ChildName);
        Assert.Equal(childEmail, letter.ChildEmail);
        Assert.Equal(text, letter.OriginalText);
        Assert.Equal(requestId, letter.RequestId);
        Assert.Equal(childReference, letter.ChildReference);
        Assert.Equal(2026, letter.SeasonYear);
        Assert.Equal(submittedAt, letter.SubmittedAtUtc);
        Assert.Equal(1, letter.Version);
        var registered = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));
        Assert.NotEqual(Guid.Empty, registered.MessageId);
        Assert.Equal(letter.LetterId, registered.AggregateId);
        Assert.Equal(requestId, registered.Headers.CorrelationId);
        Assert.Equal(1, registered.Version);
        Assert.Equal(requestId, registered.RequestId);
        Assert.Equal(childReference, registered.ChildReference);
        Assert.Equal(text, registered.OriginalText);
        Assert.Equal(1, registered.StreamVersion);
    }

    [Fact]
    public void Rehydrate_stream_applies_the_registered_event_without_raising_an_event()
    {
        var registered = new LetterRegistered(
            Guid.NewGuid(),
            Guid.NewGuid(),
            NewLetterId(),
            2026,
            "  Zoë 雪  ",
            "synthetic@example.test",
            "  Original text 雪  ",
            new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero),
            1);

        var letter = Letter.Rehydrate([registered]);

        Assert.Equal(registered.LetterId, letter.LetterId);
        Assert.Equal(registered.LetterId, letter.Id);
        Assert.Equal(registered.RequestId, letter.RequestId);
        Assert.Equal(registered.ChildReference, letter.ChildReference);
        Assert.Equal(registered.SeasonYear, letter.SeasonYear);
        Assert.Equal(registered.OriginalText, letter.OriginalText);
        Assert.Equal(1, letter.Version);
        Assert.Empty(((IAggregate)letter).GetUncommittedEvents());
    }

    [Fact]
    public void Rehydrate_stream_rejects_unknown_events_and_invalid_sequence()
    {
        Assert.Throws<ArgumentException>(() => Letter.Rehydrate([new object()]));
        var registered = new LetterRegistered(
            Guid.NewGuid(),
            Guid.NewGuid(),
            NewLetterId(),
            2026,
            "Name",
            "synthetic@example.test",
            "Text",
            DateTimeOffset.UtcNow,
            2);

        Assert.Throws<ArgumentException>(() => Letter.Rehydrate([registered]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void Register_rejects_seasons_outside_the_supported_range(int seasonYear)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Letter.Register(
            NewLetterId(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            seasonYear,
            "Name",
            "synthetic@example.test",
            "Text",
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Register_rejects_empty_identifiers_and_non_utc_timestamps()
    {
        var letterId = NewLetterId();
        var requestId = Guid.NewGuid();
        var childReference = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => Letter.Register(
            new LetterId(Guid.Empty.ToString("D")),
            requestId,
            childReference,
            2026,
            "Name",
            "synthetic@example.test",
            "Text",
            DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => Letter.Register(
            letterId,
            Guid.Empty,
            childReference,
            2026,
            "Name",
            "synthetic@example.test",
            "Text",
            DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => Letter.Register(
            letterId,
            requestId,
            Guid.Empty,
            2026,
            "Name",
            "synthetic@example.test",
            "Text",
            DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => Letter.Register(
            letterId,
            requestId,
            childReference,
            2026,
            "Name",
            "synthetic@example.test",
            "Text",
            new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.FromHours(1))));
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
