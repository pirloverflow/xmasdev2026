using System.Text;
using Muflone;
using Muflone.Core;
using Muflone.Persistence;
using Newtonsoft.Json;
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
    public async Task Handle_saves_the_real_aggregate_and_confirms_after_the_authoritative_write()
    {
        var repository = new RecordingRepository();
        var lookup = new RecordingLookup();
        var handler = CreateHandler(repository, lookup);
        var requestId = Guid.NewGuid();

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Registered, result.Kind);
        Assert.NotNull(result.LetterId);
        Assert.Null(result.EventId);
        Assert.Equal(SubmittedAt, result.SubmittedAtUtc);
        Assert.Equal(requestId, repository.CommitId);
        var letter = Assert.IsType<Letter>(repository.Aggregate);
        Assert.Equal(result.LetterId, letter.LetterId);
        var registered = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));
        Assert.Equal(requestId, registered.RequestId);
        Assert.Equal(registered.MessageId, repository.DomainEventId);
        Assert.Equal(2026, registered.SeasonYear);
        Assert.Equal(" Ada 雪 ", registered.ChildName);
        Assert.Equal("  Dear Santa, 雪  ", registered.OriginalText);
        Assert.Equal(64, LetterRequestBodyHash.Compute(
            registered.ChildName,
            registered.ChildEmail,
            registered.OriginalText).Length);
        Assert.Equal(1, repository.SaveCount);
        Assert.True(repository.ReadyAtSave);
    }

    [Fact]
    public async Task Handle_returns_validation_errors_without_saving()
    {
        var repository = new RecordingRepository();
        var handler = CreateHandler(repository, new RecordingLookup());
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
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Handle_returns_an_existing_replay_without_creating_a_new_registration()
    {
        var requestId = Guid.NewGuid();
        var existingId = Guid.NewGuid();
        var lookup = new RecordingLookup
        {
            FirstRead = Receipt(requestId, existingId, ValidRequest())
        };
        var repository = new RecordingRepository();
        var handler = CreateHandler(repository, lookup);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Replay, result.Kind);
        Assert.Equal(new LetterId(existingId.ToString("D")), result.LetterId);
        Assert.Equal(SubmittedAt, result.SubmittedAtUtc);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Handle_conflicts_when_an_existing_request_has_different_originals()
    {
        var requestId = Guid.NewGuid();
        var lookup = new RecordingLookup
        {
            FirstRead = Receipt(requestId, Guid.NewGuid(), ValidRequest() with
            {
                Text = "Different text"
            })
        };
        var repository = new RecordingRepository();
        var handler = CreateHandler(repository, lookup);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Conflict, result.Kind);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Handle_rejects_an_empty_idempotency_key_without_looking_up_or_saving()
    {
        var lookup = new RecordingLookup();
        var repository = new RecordingRepository();
        var handler = CreateHandler(repository, lookup);

        var result = await handler.HandleAsync(Guid.Empty, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Invalid, result.Kind);
        Assert.Contains("idempotencyKey", result.Errors!.Keys);
        Assert.Equal(0, lookup.FindCount);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Handle_preserves_the_domain_payload_limit_without_counting_private_envelope_bytes()
    {
        var repository = new RecordingRepository();
        var handler = CreateHandler(repository, new RecordingLookup());
        var request = ValidRequest() with { Text = new string('x', 132 * 1024) };

        var result = await handler.HandleAsync(Guid.NewGuid(), request, CancellationToken.None);

        Assert.Equal(SubmissionResultKind.TooLarge, result.Kind);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Handle_accepts_a_valid_domain_payload_when_the_package_envelope_exceeds_the_limit()
    {
        const int maximumDomainPayloadBytes = 128 * 1024;
        var sample = Letter.Register(
            new LetterId(Guid.NewGuid().ToString("D")),
            Guid.NewGuid(),
            Guid.NewGuid(),
            2026,
            " Ada 雪 ",
            "synthetic@example.test",
            "x",
            SubmittedAt);
        var sampleEvent = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)sample).GetUncommittedEvents().Cast<object>()));
        var domainPayloadBaseBytes = LetterRegistrationPayload.Serialize(sampleEvent).Length - 1;
        var packageEnvelopeBaseBytes = Encoding.UTF8.GetByteCount(JsonConvert.SerializeObject(sampleEvent)) - 1;
        var textLength = maximumDomainPayloadBytes - domainPayloadBaseBytes;
        var request = ValidRequest() with { Text = new string('x', textLength) };
        var candidate = Letter.Register(
            new LetterId(Guid.NewGuid().ToString("D")),
            Guid.NewGuid(),
            Guid.NewGuid(),
            2026,
            request.ChildName,
            request.ChildEmail,
            request.Text,
            SubmittedAt);
        var candidateEvent = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)candidate).GetUncommittedEvents().Cast<object>()));

        Assert.Equal(maximumDomainPayloadBytes, LetterRegistrationPayload.Serialize(candidateEvent).Length);
        Assert.True(Encoding.UTF8.GetByteCount(JsonConvert.SerializeObject(candidateEvent)) > maximumDomainPayloadBytes);

        var repository = new RecordingRepository();
        var result = await CreateHandler(repository, new RecordingLookup())
            .HandleAsync(Guid.NewGuid(), request, CancellationToken.None);

        Assert.True(packageEnvelopeBaseBytes > domainPayloadBaseBytes);
        Assert.Equal(SubmissionResultKind.Registered, result.Kind);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Handle_confirms_the_candidate_after_a_post_commit_write_failure()
    {
        var lookup = new RecordingLookup();
        var repository = new RecordingRepository
        {
            SaveException = new LetterRegistrationPersistenceException(
                LetterRegistrationWriteFailure.Unknown,
                new IOException("position update failed")),
            AfterSave = aggregate =>
            {
                var letter = Assert.IsType<Letter>(aggregate);
                var registered = Assert.IsType<LetterRegistered>(
                    Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));
                lookup.AfterWriteRead = Receipt(
                    letter.RequestId,
                    Guid.Parse(letter.LetterId.Value),
                    ValidRequest()) with { DomainEventId = registered.MessageId };
            }
        };
        var handler = CreateHandler(repository, lookup);

        var result = await handler.HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Registered, result.Kind);
        Assert.Equal(1, repository.SaveCount);
        Assert.Equal(2, lookup.FindCount);
    }

    [Fact]
    public async Task Handle_replays_the_concurrent_winner_after_a_write_failure()
    {
        var requestId = Guid.NewGuid();
        var winnerId = Guid.NewGuid();
        var lookup = new RecordingLookup
        {
            AfterWriteRead = Receipt(requestId, winnerId, ValidRequest())
        };
        var repository = new RecordingRepository
        {
            SaveException = new LetterRegistrationPersistenceException(
                LetterRegistrationWriteFailure.Unknown,
                new IOException("position update failed"))
        };
        var handler = CreateHandler(repository, lookup);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Replay, result.Kind);
        Assert.Equal(new LetterId(winnerId.ToString("D")), result.LetterId);
        Assert.Equal(2, lookup.FindCount);
    }

    [Fact]
    public async Task Handle_conflicts_with_a_different_concurrent_winner_after_a_write_failure()
    {
        var requestId = Guid.NewGuid();
        var lookup = new RecordingLookup
        {
            AfterWriteRead = Receipt(requestId, Guid.NewGuid(), ValidRequest() with
            {
                Text = "Different text"
            })
        };
        var repository = new RecordingRepository
        {
            SaveException = new LetterRegistrationPersistenceException(
                LetterRegistrationWriteFailure.Unknown,
                new IOException("position update failed"))
        };
        var handler = CreateHandler(repository, lookup);

        var result = await handler.HandleAsync(requestId, ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Conflict, result.Kind);
    }

    [Theory]
    [InlineData(LetterRegistrationWriteFailure.RollbackCandidate, SubmissionResultKind.RolledBack)]
    [InlineData(LetterRegistrationWriteFailure.Unknown, SubmissionResultKind.Unknown)]
    public async Task Handle_distinguishes_unverified_rollback_from_unknown(
        LetterRegistrationWriteFailure failure,
        SubmissionResultKind expected)
    {
        var repository = new RecordingRepository
        {
            SaveException = new LetterRegistrationPersistenceException(failure, new IOException("write failed"))
        };
        var result = await CreateHandler(repository, new RecordingLookup())
            .HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None);

        Assert.Equal(expected, result.Kind);
    }

    [Fact]
    public async Task Handle_reports_unknown_when_authoritative_recheck_fails()
    {
        var lookup = new RecordingLookup
        {
            SecondReadException = new LetterRegistrationLookupException(new IOException("read failed"))
        };
        var repository = new RecordingRepository
        {
            SaveException = new LetterRegistrationPersistenceException(
                LetterRegistrationWriteFailure.RollbackCandidate,
                new IOException("write failed"))
        };

        var result = await CreateHandler(repository, lookup)
            .HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Unknown, result.Kind);
    }

    [Fact]
    public async Task Handle_propagates_unclassified_write_errors_and_cancellation()
    {
        var repository = new RecordingRepository
        {
            SaveException = new InvalidOperationException("unexpected failure")
        };
        var handler = CreateHandler(repository, new RecordingLookup());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None));

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateHandler(new RecordingRepository(), new RecordingLookup())
                .HandleAsync(Guid.NewGuid(), ValidRequest(), cancellation.Token));
    }

    [Fact]
    public async Task Handle_does_not_save_when_the_existing_registration_readiness_gate_is_closed()
    {
        var repository = new RecordingRepository();
        var readiness = new RecordingReadiness { IsReady = false };
        var handler = CreateHandler(repository, new RecordingLookup(), readiness);

        var result = await handler.HandleAsync(Guid.NewGuid(), ValidRequest(), CancellationToken.None);

        Assert.Equal(SubmissionResultKind.RolledBack, result.Kind);
        Assert.Equal(0, repository.SaveCount);
    }

    private static SubmitLetterHandler CreateHandler(
        RecordingRepository repository,
        RecordingLookup lookup,
        RecordingReadiness? readiness = null) =>
        new(repository, lookup, readiness ?? new RecordingReadiness(), new FixedTimeProvider(SubmittedAt), 2026);

    private static LetterRegistrationReceipt Receipt(
        Guid requestId,
        Guid letterId,
        SubmitLetterRequest request) =>
        new(
            requestId,
            letterId,
            SubmittedAt,
            LetterRequestBodyHash.Compute(request.ChildName, request.ChildEmail, request.Text),
            request.ChildName,
            request.ChildEmail,
            request.Text);

    private static SubmitLetterRequest ValidRequest() => new()
    {
        ChildName = " Ada 雪 ",
        ChildEmail = "synthetic@example.test",
        Text = "  Dear Santa, 雪  "
    };

    private sealed class RecordingRepository : IRepository
    {
        public Exception? SaveException { get; init; }

        public Action<IAggregate>? AfterSave { get; init; }

        public IAggregate? Aggregate { get; private set; }

        public Guid CommitId { get; private set; }

        public Guid DomainEventId { get; private set; }

        public int SaveCount { get; private set; }

        public bool ReadyAtSave { get; private set; }

        public Task<TAggregate?> GetByIdAsync<TAggregate>(
            IDomainId id,
            CancellationToken cancellationToken = default)
            where TAggregate : class, IAggregate =>
            Task.FromResult<TAggregate?>(null);

        public Task<TAggregate?> GetByIdAsync<TAggregate>(
            IDomainId id,
            long version,
            CancellationToken cancellationToken = default)
            where TAggregate : class, IAggregate =>
            Task.FromResult<TAggregate?>(null);

        public Task SaveAsync(
            IAggregate aggregate,
            Guid commitId,
            CancellationToken cancellationToken = default)
        {
            Save(aggregate, commitId);
            return Task.CompletedTask;
        }

        public Task SaveAsync(
            IAggregate aggregate,
            Guid commitId,
            Action<IDictionary<string, object>> updateHeaders,
            CancellationToken cancellationToken = default)
        {
            Save(aggregate, commitId);
            return Task.CompletedTask;
        }

        public void Dispose()
        {
        }

        private void Save(IAggregate aggregate, Guid commitId)
        {
            Aggregate = aggregate;
            CommitId = commitId;
            DomainEventId = ((IAggregate)aggregate).GetUncommittedEvents()
                .Cast<LetterRegistered>()
                .Single()
                .MessageId;
            SaveCount++;
            ReadyAtSave = true;
            AfterSave?.Invoke(aggregate);
            if (SaveException is not null)
            {
                throw SaveException;
            }
        }
    }

    private sealed class RecordingLookup : ILetterRegistrationLookup
    {
        public LetterRegistrationReceipt? FirstRead { get; init; }

        public LetterRegistrationReceipt? AfterWriteRead { get; set; }

        public Exception? SecondReadException { get; init; }

        public int FindCount { get; private set; }

        public Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
            Guid requestId,
            CancellationToken cancellationToken)
        {
            FindCount++;
            cancellationToken.ThrowIfCancellationRequested();
            if (FindCount > 1 && SecondReadException is not null)
            {
                return Task.FromException<LetterRegistrationReceipt?>(SecondReadException);
            }

            return Task.FromResult(FindCount == 1 ? FirstRead : AfterWriteRead);
        }
    }

    private sealed class RecordingReadiness : ILetterRegistrationReadiness
    {
        public bool IsReady { get; init; } = true;

        public Task<bool> IsReadyAsync(CancellationToken cancellationToken) =>
            Task.FromResult(IsReady);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
