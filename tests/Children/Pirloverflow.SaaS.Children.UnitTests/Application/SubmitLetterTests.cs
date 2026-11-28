using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class SubmitLetterTests
{
    private static readonly DateTimeOffset SubmittedAt =
        new(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_commits_one_domain_registration_and_returns_receipt_only_after_success()
    {
        var store = new RecordingStore { CommitOutcome = LetterRegistrationCommitOutcome.Registered };
        var handler = CreateHandler(store);
        var requestId = Guid.NewGuid();

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Registered, result.Kind);
        Assert.NotNull(result.LetterId);
        Assert.Null(result.EventId);
        Assert.Equal(SubmittedAt, result.SubmittedAtUtc);
        var commit = Assert.IsType<LetterRegistrationCommit>(store.Commit);
        Assert.Equal(requestId, commit.RequestId);
        Assert.Equal(result.LetterId, new LetterId(commit.LetterId.ToString("D")));
        Assert.NotEqual(Guid.Empty, commit.DomainEventId);
        Assert.NotEqual(Guid.Empty, commit.ChildReference);
        Assert.NotEqual(Guid.Empty, commit.PlannedIntegrationEventId);
        Assert.Equal(2026, commit.SeasonYear);
        Assert.Equal(1, store.CommitCount);
        Assert.Equal(" Ada 雪 ", commit.ChildName);
        Assert.Equal("  Dear Santa, 雪  ", commit.OriginalText);
        Assert.Equal(64, commit.RequestBodyHash.Length);
    }

    [Theory]
    [InlineData(LetterRegistrationCommitOutcome.RolledBack, SubmissionResultKind.RolledBack)]
    [InlineData(LetterRegistrationCommitOutcome.Unknown, SubmissionResultKind.Unknown)]
    [InlineData(LetterRegistrationCommitOutcome.Conflict, SubmissionResultKind.Conflict)]
    [InlineData(LetterRegistrationCommitOutcome.TooLarge, SubmissionResultKind.TooLarge)]
    public async Task Handle_does_not_return_a_receipt_when_registration_is_not_confirmed(
        LetterRegistrationCommitOutcome outcome,
        SubmissionResultKind expectedKind)
    {
        var store = new RecordingStore { CommitOutcome = outcome };
        var handler = CreateHandler(store);

        var result = await handler.HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None);

        Assert.Equal(expectedKind, result.Kind);
        Assert.Null(result.LetterId);
        Assert.Null(result.EventId);
        Assert.Null(result.SubmittedAtUtc);
    }

    [Fact]
    public async Task Handle_returns_validation_errors_without_committing()
    {
        var store = new RecordingStore();
        var handler = CreateHandler(store);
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
    }

    [Fact]
    public async Task Handle_returns_the_durable_winner_after_a_concurrent_replay()
    {
        var requestId = Guid.NewGuid();
        var winnerId = Guid.NewGuid();
        var store = new RecordingStore
        {
            CommitOutcome = LetterRegistrationCommitOutcome.Replay,
            ConcurrentWinnerLetterId = winnerId,
            ConcurrentWinnerSubmittedAt = SubmittedAt.AddMinutes(-1)
        };
        var handler = CreateHandler(store);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Replay, result.Kind);
        Assert.Equal(new LetterId(winnerId.ToString("D")), result.LetterId);
        Assert.Equal(SubmittedAt.AddMinutes(-1), result.SubmittedAtUtc);
        Assert.Null(result.EventId);
        Assert.Equal(2, store.FindCount);
    }

    [Fact]
    public async Task Handle_recovers_an_uncertain_commit_by_request_id_and_original_hash()
    {
        var requestId = Guid.NewGuid();
        var winnerId = Guid.NewGuid();
        var store = new RecordingStore
        {
            CommitOutcome = LetterRegistrationCommitOutcome.Unknown,
            ConcurrentWinnerLetterId = winnerId,
            ConcurrentWinnerSubmittedAt = SubmittedAt
        };
        var handler = CreateHandler(store);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Replay, result.Kind);
        Assert.Equal(new LetterId(winnerId.ToString("D")), result.LetterId);
        Assert.Equal(SubmittedAt, result.SubmittedAtUtc);
        Assert.Equal(2, store.FindCount);
    }

    [Fact]
    public async Task Handle_returns_existing_replay_without_creating_a_new_registration()
    {
        var requestId = Guid.NewGuid();
        var existingId = new LetterId(Guid.NewGuid().ToString("D"));
        var store = new RecordingStore
        {
            FirstRead = new LetterRegistrationReceipt(
                requestId,
                Guid.Parse(existingId.Value),
                SubmittedAt,
                null,
                " Ada 雪 ",
                "synthetic@example.test",
                "  Dear Santa, 雪  ")
        };
        var handler = CreateHandler(store);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Replay, result.Kind);
        Assert.Equal(existingId, result.LetterId);
        Assert.Equal(SubmittedAt, result.SubmittedAtUtc);
        Assert.Null(store.Commit);
    }

    [Fact]
    public async Task Handle_conflicts_when_an_existing_request_has_different_originals()
    {
        var requestId = Guid.NewGuid();
        var store = new RecordingStore
        {
            FirstRead = new LetterRegistrationReceipt(
                requestId,
                Guid.NewGuid(),
                SubmittedAt,
                null,
                "Different name",
                "synthetic@example.test",
                "Different text")
        };
        var handler = CreateHandler(store);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Conflict, result.Kind);
        Assert.Null(store.Commit);
    }

    private static SubmitLetterHandler CreateHandler(RecordingStore store) =>
        new(store, new FixedTimeProvider(SubmittedAt), 2026);

    private static SubmitLetterRequest ValidRequest() => new()
    {
        ChildName = " Ada 雪 ",
        ChildEmail = "synthetic@example.test",
        Text = "  Dear Santa, 雪  "
    };

    private sealed class RecordingStore : ILetterEventStore
    {
        public LetterRegistrationCommitOutcome CommitOutcome { get; init; }

        public LetterRegistrationReceipt? FirstRead { get; init; }

        public Guid? ConcurrentWinnerLetterId { get; init; }

        public DateTimeOffset? ConcurrentWinnerSubmittedAt { get; init; }

        public LetterRegistrationCommit? Commit { get; private set; }

        public int FindCount { get; private set; }

        public int CommitCount { get; private set; }

        public Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
            Guid requestId,
            CancellationToken cancellationToken)
        {
            FindCount++;
            if (FindCount == 1)
            {
                return Task.FromResult(FirstRead);
            }

            if (Commit is not null && ConcurrentWinnerLetterId is { } winnerId)
            {
                return Task.FromResult<LetterRegistrationReceipt?>(new LetterRegistrationReceipt(
                    requestId,
                    winnerId,
                    ConcurrentWinnerSubmittedAt!.Value,
                    Commit.RequestBodyHash,
                    Commit.ChildName,
                    Commit.ChildEmail,
                    Commit.OriginalText));
            }

            return Task.FromResult<LetterRegistrationReceipt?>(null);
        }

        public Task<IReadOnlyList<StoredLetterDomainEvent>> ReadStreamAsync(
            Guid letterId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StoredLetterDomainEvent>>([]);

        public Task<LetterRegistrationCommitOutcome> CommitRegistrationAsync(
            LetterRegistrationCommit registration,
            CancellationToken cancellationToken)
        {
            CommitCount++;
            Commit = registration;
            return Task.FromResult(CommitOutcome);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
