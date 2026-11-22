using System.Text;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class SubmitLetterTests
{
    private static readonly DateTimeOffset SubmittedAt =
        new(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_commits_the_public_event_and_returns_receipt_only_after_success()
    {
        var store = new RecordingStore { CommitOutcome = SubmissionCommitOutcome.Registered };
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(store, serializer);
        var requestId = Guid.NewGuid();

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Registered, result.Kind);
        Assert.NotNull(result.LetterId);
        Assert.NotNull(result.EventId);
        Assert.Equal(SubmittedAt, result.SubmittedAtUtc);
        var commit = Assert.IsType<SubmissionCommit>(store.Commit);
        Assert.Equal(requestId, commit.RequestId);
        Assert.Equal(result.LetterId, commit.LetterId);
        Assert.Equal(1, commit.AggregateVersion);
        Assert.Equal(1, store.CommitCount);
        Assert.Equal("serialized-event", Encoding.UTF8.GetString(commit.PayloadUtf8.Span));
        Assert.Equal(" Ada 雪 ", commit.ChildName);
        Assert.Equal("  Dear Santa, 雪  ", commit.OriginalText);

        var publicEvent = Assert.IsType<ChildrenLetterSubmittedV1>(serializer.Event);
        Assert.Equal(requestId, publicEvent.RequestId);
        Assert.Equal(result.EventId, publicEvent.EventId);
        Assert.Equal(Guid.Parse(result.LetterId!.Value), publicEvent.LetterId);
        Assert.Equal("  Dear Santa, 雪  ", publicEvent.Data.OriginalText);
    }

    [Theory]
    [InlineData(SubmissionCommitOutcome.RolledBack, SubmissionResultKind.RolledBack)]
    [InlineData(SubmissionCommitOutcome.Unknown, SubmissionResultKind.Unknown)]
    [InlineData(SubmissionCommitOutcome.Conflict, SubmissionResultKind.Conflict)]
    public async Task Handle_does_not_return_a_receipt_when_commit_is_not_confirmed(
        SubmissionCommitOutcome outcome,
        SubmissionResultKind expectedKind)
    {
        var store = new RecordingStore { CommitOutcome = outcome };
        var handler = CreateHandler(store, new RecordingSerializer());

        var result = await handler.HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None);

        Assert.Equal(expectedKind, result.Kind);
        Assert.Null(result.LetterId);
        Assert.Null(result.EventId);
        Assert.Null(result.SubmittedAtUtc);
    }

    [Fact]
    public async Task Handle_returns_validation_errors_without_serializing_or_committing()
    {
        var store = new RecordingStore();
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(store, serializer);
        var request = new SubmitLetterRequest
        {
            ChildName = " ",
            ChildEmail = "not-an-email",
            Text = ""
        };

        var result = await handler.HandleAsync(Guid.NewGuid(), request, CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Invalid, result.Kind);
        Assert.Equal(
            new[] { "childEmail", "childName", "text" },
            result.Errors!.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(0, store.CommitCount);
        Assert.Null(serializer.Event);
    }

    [Fact]
    public async Task Handle_returns_too_large_when_event_serialization_exceeds_the_limit()
    {
        var store = new RecordingStore();
        var handler = CreateHandler(store, new TooLargeSerializer());

        var result = await handler.HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.TooLarge, result.Kind);
        Assert.Equal(0, store.CommitCount);
    }

    [Fact]
    public async Task Handle_returns_the_durable_winner_after_a_concurrent_replay()
    {
        var requestId = Guid.NewGuid();
        var winnerId = new LetterId(Guid.NewGuid().ToString("D"));
        var winner = new StoredSubmission(
            requestId,
            winnerId,
            " Ada 雪 ",
            "synthetic@example.test",
            "  Dear Santa, 雪  ",
            SubmittedAt.AddMinutes(-1));
        var store = new RecordingStore
        {
            CommitOutcome = SubmissionCommitOutcome.Replay,
            ReadAfterCommit = winner
        };
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(store, serializer);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Replay, result.Kind);
        Assert.Equal(winnerId, result.LetterId);
        Assert.Equal(winner.SubmittedAtUtc, result.SubmittedAtUtc);
        Assert.Null(result.EventId);
        Assert.Equal(2, store.FindCount);
    }

    [Fact]
    public async Task Handle_returns_existing_replay_without_creating_a_new_event_or_commit()
    {
        var requestId = Guid.NewGuid();
        var existingId = new LetterId(Guid.NewGuid().ToString("D"));
        var store = new RecordingStore
        {
            FirstRead = new StoredSubmission(
                requestId,
                existingId,
                " Ada 雪 ",
                "synthetic@example.test",
                "  Dear Santa, 雪  ",
                SubmittedAt)
        };
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(store, serializer);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Replay, result.Kind);
        Assert.Equal(existingId, result.LetterId);
        Assert.Equal(SubmittedAt, result.SubmittedAtUtc);
        Assert.Null(store.Commit);
        Assert.Null(serializer.Event);
    }

    private static SubmitLetterHandler CreateHandler(RecordingStore store, ISubmissionEventSerializer serializer) =>
        new(store, serializer, new FixedTimeProvider(SubmittedAt));

    private static SubmitLetterRequest ValidRequest() => new()
    {
        ChildName = " Ada 雪 ",
        ChildEmail = "synthetic@example.test",
        Text = "  Dear Santa, 雪  "
    };

    private sealed class RecordingStore : ISubmissionStore
    {
        public SubmissionCommitOutcome CommitOutcome { get; init; }

        public StoredSubmission? FirstRead { get; init; }

        public StoredSubmission? ReadAfterCommit { get; init; }

        public SubmissionCommit? Commit { get; private set; }

        public int FindCount { get; private set; }

        public int CommitCount { get; private set; }

        public Task<StoredSubmission?> FindByRequestIdAsync(Guid requestId, CancellationToken cancellationToken)
        {
            FindCount++;
            return Task.FromResult(FindCount == 1 ? FirstRead : ReadAfterCommit);
        }

        public Task<SubmissionCommitOutcome> CommitAsync(
            SubmissionCommit submission,
            CancellationToken cancellationToken)
        {
            CommitCount++;
            Commit = submission;
            return Task.FromResult(CommitOutcome);
        }
    }

    private sealed class RecordingSerializer : ISubmissionEventSerializer
    {
        public ChildrenLetterSubmittedV1? Event { get; private set; }

        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent)
        {
            Event = integrationEvent;
            return new SerializedIntegrationEvent("serialized-event"u8.ToArray(), null, null);
        }
    }

    private sealed class TooLargeSerializer : ISubmissionEventSerializer
    {
        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent) =>
            throw new IntegrationEventTooLargeException();
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
