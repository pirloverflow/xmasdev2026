using Muflone;
using Muflone.Core;
using Muflone.Persistence.Sql.Helpers;
using Muflone.Persistence.Sql.Models;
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
        Assert.Equal(childReference, registered.ChildReference);
        Assert.Equal(childName, registered.ChildName);
        Assert.Equal(childEmail, registered.ChildEmail);
        Assert.Equal(originalText, registered.OriginalText);
        Assert.Equal(submittedAt, registered.SubmittedAtUtc);
        Assert.Equal(1, registered.StreamVersion);
        Assert.Equal(requestId, registered.Headers.CorrelationId);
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
        Assert.Equal(registered.ChildName, letter.ChildName);
        Assert.Equal(registered.ChildEmail, letter.ChildEmail);
        Assert.Equal(registered.OriginalText, letter.OriginalText);
        Assert.Equal(registered.SubmittedAtUtc, letter.SubmittedAtUtc);
        Assert.Empty(((IAggregate)letter).GetUncommittedEvents());
    }

    [Fact]
    public void Register_rejects_empty_identifiers_and_non_utc_time()
    {
        var id = NewLetterId();
        var requestId = Guid.NewGuid();
        var childReference = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        void Register(LetterId letterId, Guid request, Guid child, DateTimeOffset time) =>
            Letter.Register(letterId, request, child, "Ada", "ada@example.test", "text", time);

        Assert.Throws<ArgumentException>(() => Register(new LetterId(Guid.Empty.ToString()), requestId, childReference, now));
        Assert.Throws<ArgumentException>(() => Register(id, Guid.Empty, childReference, now));
        Assert.Throws<ArgumentException>(() => Register(id, requestId, Guid.Empty, now));
        Assert.Throws<ArgumentException>(() => Register(id, requestId, childReference, now.ToOffset(TimeSpan.FromHours(1))));
    }

    [Fact]
    public void Registration_event_round_trips_through_muflone_serialization()
    {
        var submittedAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        var letter = Letter.Register(NewLetterId(), Guid.NewGuid(), Guid.NewGuid(),
            " Ada ", "ada@example.test", " Regalo 🎁 ", submittedAt);
        var original = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));
        var serialized = RepositoryHelper.ToEventData(Guid.NewGuid(), original, new Dictionary<string, object>());

        var restored = Assert.IsType<LetterRegistered>(RepositoryHelper.DeserializeEvent(
            new ResolvedEvent(System.Text.Encoding.UTF8.GetBytes(serialized.Metadata),
                System.Text.Encoding.UTF8.GetBytes(serialized.Data))));

        Assert.Equal(original.LetterId, restored.LetterId);
        Assert.Equal(original.RequestId, restored.RequestId);
        Assert.Equal(original.ChildReference, restored.ChildReference);
        Assert.Equal(original.ChildName, restored.ChildName);
        Assert.Equal(original.ChildEmail, restored.ChildEmail);
        Assert.Equal(original.OriginalText, restored.OriginalText);
        Assert.Equal(original.SubmittedAtUtc, restored.SubmittedAtUtc);
        Assert.Equal(original.StreamVersion, restored.StreamVersion);
        Assert.Equal(original.Headers.CorrelationId, restored.Headers.CorrelationId);
        Assert.Equal(original.MessageId, restored.MessageId);
        var aggregate = Assert.IsType<Letter>(Activator.CreateInstance(typeof(Letter), nonPublic: true));
        ((IAggregate)aggregate).ApplyEvent(restored);
        Assert.Equal(original.LetterId, aggregate.LetterId);
        Assert.Equal(original.RequestId, aggregate.RequestId);
        Assert.Equal(original.ChildReference, aggregate.ChildReference);
        Assert.Equal(original.OriginalText, aggregate.OriginalText);
        Assert.Equal(1, aggregate.Version);
        Assert.Empty(((IAggregate)aggregate).GetUncommittedEvents());
    }

    private static LetterId NewLetterId() => new(Guid.NewGuid().ToString("D"));
}
