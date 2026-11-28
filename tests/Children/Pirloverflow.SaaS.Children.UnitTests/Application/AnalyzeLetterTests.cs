using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class AnalyzeLetterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_completes_explicit_wishes_with_verbatim_evidence_and_application_ids()
    {
        const string original = "I wish for 2 books and a red bicycle.";
        var work = CreateWork(original);
        var analyzer = new FakeAnalyzer(WishAnalysisResult.Success(
        [
            new AnalyzedWish("2 books", "2"),
            new AnalyzedWish("a red bicycle", null)
        ]));
        var store = new RecordingWorkStore();
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(analyzer, store, serializer);

        var result = await handler.HandleAsync(work, CancellationToken.None);

        Assert.Equal(LetterAnalysisCommitOutcome.Completed, result);
        var completion = Assert.IsType<LetterAnalysisCompletion>(store.Completion);
        Assert.Equal(original, work.OriginalText);
        Assert.Collection(
            completion.Wishes,
            first =>
            {
                Assert.Equal(1, first.Ordinal);
                Assert.Equal("2 books", first.OriginalText);
                Assert.Equal("2", first.OriginalQuantityText);
            },
            second =>
            {
                Assert.Equal(2, second.Ordinal);
                Assert.Equal("a red bicycle", second.OriginalText);
                Assert.Null(second.OriginalQuantityText);
            });
        Assert.NotEqual(completion.Wishes[0].WishId, completion.Wishes[1].WishId);
        Assert.All(completion.Wishes, wish => Assert.Equal(work.LetterId, wish.LetterId));
        Assert.Equal(work.PlannedIntegrationEventId, serializer.Event!.EventId);
        Assert.Equal(work.LetterId, serializer.Event.CorrelationId);
        Assert.Equal(work.RequestId, serializer.Event.CausationId);
        Assert.Equal(Now, serializer.Event.OccurredAtUtc);
        Assert.Equal(original, serializer.Event.Data.OriginalText);
        Assert.Equal(2, serializer.Event.Data.Wishes.Count);
        Assert.Equal(1, store.CompletionCount);
        Assert.Equal(0, store.DiscardCount);
    }

    [Fact]
    public async Task Handle_assigns_separate_ids_to_repeated_verbatim_occurrences()
    {
        const string original = "two books, then two books";
        var work = CreateWork(original);
        var store = new RecordingWorkStore();
        var handler = CreateHandler(
            new FakeAnalyzer(WishAnalysisResult.Success(
            [
                new AnalyzedWish("two books", "two"),
                new AnalyzedWish("two books", "two")
            ])),
            store,
            new RecordingSerializer());

        await handler.HandleAsync(work, CancellationToken.None);

        var wishes = Assert.IsType<LetterAnalysisCompletion>(store.Completion).Wishes;
        Assert.Equal(new[] { 1, 2 }, wishes.Select(wish => wish.Ordinal));
        Assert.NotEqual(wishes[0].WishId, wishes[1].WishId);
    }

    [Fact]
    public async Task Handle_blocks_invented_or_inconsistent_evidence_without_creating_an_event()
    {
        var work = CreateWork("I hope you have a lovely holiday.");
        var store = new RecordingWorkStore();
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(
            new FakeAnalyzer(WishAnalysisResult.Success(
            [
                new AnalyzedWish("a new car", null)
            ])),
            store,
            serializer);

        var result = await handler.HandleAsync(work, CancellationToken.None);

        Assert.Equal(LetterAnalysisCommitOutcome.Blocked, result);
        Assert.Equal("wish_not_found_in_original", store.LastSafeErrorCode);
        Assert.Null(store.Completion);
        Assert.Equal(0, store.DiscardCount);
        Assert.Null(serializer.Event);
    }

    [Fact]
    public async Task Handle_blocks_quantity_not_present_in_the_same_evidence()
    {
        var store = new RecordingWorkStore();
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(
            new FakeAnalyzer(WishAnalysisResult.Success(
            [
                new AnalyzedWish("a red bicycle", "two")
            ])),
            store,
            serializer);

        var result = await handler.HandleAsync(CreateWork("I wish for a red bicycle."), CancellationToken.None);

        Assert.Equal(LetterAnalysisCommitOutcome.Blocked, result);
        Assert.Equal("invalid_wish_evidence", store.LastSafeErrorCode);
        Assert.Null(store.Completion);
        Assert.Null(serializer.Event);
    }

    [Fact]
    public async Task Handle_discards_valid_empty_analysis_without_creating_an_event()
    {
        var store = new RecordingWorkStore();
        var serializer = new RecordingSerializer();
        var handler = CreateHandler(
            new FakeAnalyzer(WishAnalysisResult.Success(Array.Empty<AnalyzedWish>())),
            store,
            serializer);

        var result = await handler.HandleAsync(CreateWork("Thank you for everything."), CancellationToken.None);

        Assert.Equal(LetterAnalysisCommitOutcome.Discarded, result);
        Assert.Equal("no_explicit_wishes", store.DiscardReason);
        Assert.Equal(1, store.DiscardCount);
        Assert.Null(store.Completion);
        Assert.Null(serializer.Event);
    }

    [Theory]
    [InlineData(WishAnalysisOutcome.Refusal, "provider_refusal", LetterAnalysisCommitOutcome.Blocked)]
    [InlineData(WishAnalysisOutcome.InvalidOutput, "analysis_truncated", LetterAnalysisCommitOutcome.Blocked)]
    [InlineData(WishAnalysisOutcome.TransientFailure, "provider_unavailable", LetterAnalysisCommitOutcome.RetryScheduled)]
    public async Task Handle_never_turns_analysis_failures_into_empty_success(
        WishAnalysisOutcome outcome,
        string expectedErrorCode,
        LetterAnalysisCommitOutcome expectedStoreOutcome)
    {
        var store = new RecordingWorkStore();
        var resultFromAnalyzer = outcome switch
        {
            WishAnalysisOutcome.Refusal => WishAnalysisResult.Refusal("provider_refusal"),
            WishAnalysisOutcome.InvalidOutput => WishAnalysisResult.InvalidOutput("analysis_truncated"),
            _ => WishAnalysisResult.TransientFailure("provider_unavailable", TimeSpan.FromSeconds(10))
        };
        var handler = CreateHandler(
            new FakeAnalyzer(resultFromAnalyzer),
            store,
            new RecordingSerializer());

        var result = await handler.HandleAsync(CreateWork("I wish for a kite."), CancellationToken.None);

        Assert.Equal(expectedStoreOutcome, result);
        Assert.Equal(expectedErrorCode, store.LastSafeErrorCode);
        Assert.Null(store.Completion);
        Assert.Equal(0, store.DiscardCount);
        if (outcome == WishAnalysisOutcome.TransientFailure)
        {
            Assert.Equal(Now.AddSeconds(10), store.RetryAtUtc);
        }
        else
        {
            Assert.Null(store.RetryAtUtc);
        }
    }

    [Fact]
    public async Task Handle_blocks_payload_over_128_kib_without_truncating_or_completing()
    {
        var store = new RecordingWorkStore();
        var serializer = new RecordingSerializer(new byte[(128 * 1024) + 1]);
        var handler = CreateHandler(
            new FakeAnalyzer(WishAnalysisResult.Success([new AnalyzedWish("a kite", null)])),
            store,
            serializer);

        var result = await handler.HandleAsync(CreateWork("I wish for a kite."), CancellationToken.None);

        Assert.Equal(LetterAnalysisCommitOutcome.Blocked, result);
        Assert.Equal("integration_payload_too_large", store.LastSafeErrorCode);
        Assert.Null(store.Completion);
        Assert.Equal(0, store.DiscardCount);
    }

    [Fact]
    public async Task Handle_propagates_cancellation_without_committing_or_discarding()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var store = new RecordingWorkStore();
        var handler = CreateHandler(
            new FakeAnalyzer(cancellation.Token),
            store,
            new RecordingSerializer());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => handler.HandleAsync(CreateWork("I wish for a kite."), cancellation.Token));

        Assert.Null(store.Completion);
        Assert.Equal(0, store.DiscardCount);
    }

    [Fact]
    public async Task Handle_blocks_after_the_retry_budget_is_exhausted()
    {
        var store = new RecordingWorkStore();
        var handler = CreateHandler(
            new FakeAnalyzer(WishAnalysisResult.TransientFailure("provider_unavailable")),
            store,
            new RecordingSerializer(),
            new LetterAnalysisRetryPolicy(1, 5, 60, () => 0.5));

        var result = await handler.HandleAsync(CreateWork("I wish for a kite."), CancellationToken.None);

        Assert.Equal(LetterAnalysisCommitOutcome.Blocked, result);
        Assert.Equal("analysis_retry_budget_exhausted", store.LastSafeErrorCode);
        Assert.Null(store.RetryAtUtc);
    }

    private static AnalyzeLetterHandler CreateHandler(
        ILetterWishAnalyzer analyzer,
        RecordingWorkStore store,
        RecordingSerializer serializer,
        LetterAnalysisRetryPolicy? retryPolicy = null) =>
        new(
            analyzer,
            store,
            serializer,
            new FixedTimeProvider(Now),
            retryPolicy ?? new LetterAnalysisRetryPolicy(8, 5, 60, () => 0.5));

    private static LetterAnalysisWork CreateWork(string originalText) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            2026,
            "Ada",
            "ada@example.test",
            originalText,
            Now.AddMinutes(-1),
            Guid.NewGuid(),
            "rules-v1",
            1,
            Guid.NewGuid(),
            Now.AddMinutes(2),
            new byte[] { 1, 2, 3 },
            "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
            null);

    private sealed class FakeAnalyzer(WishAnalysisResult result) : ILetterWishAnalyzer
    {
        private readonly CancellationToken? _cancellationToken = null;

        public FakeAnalyzer(CancellationToken cancellationToken) : this(WishAnalysisResult.Success([])) =>
            _cancellationToken = cancellationToken;

        public Task<WishAnalysisResult> AnalyzeAsync(string originalText, CancellationToken cancellationToken) =>
            _cancellationToken is { } token
                ? Task.FromCanceled<WishAnalysisResult>(token)
                : Task.FromResult(result);
    }

    private sealed class RecordingSerializer(byte[]? payload = null) : IIntegrationEventSerializer
    {
        public ChildrenLetterSubmittedV2? Event { get; private set; }

        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent) =>
            throw new NotSupportedException();

        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV2 integrationEvent)
        {
            Event = integrationEvent;
            return new SerializedIntegrationEvent(payload ?? [1, 2, 3], integrationEvent.TraceParent, integrationEvent.TraceState);
        }
    }

    private sealed class RecordingWorkStore : ILetterAnalysisWorkStore
    {
        public LetterAnalysisCompletion? Completion { get; private set; }

        public int CompletionCount { get; private set; }

        public int DiscardCount { get; private set; }

        public string? DiscardReason { get; private set; }

        public string? LastSafeErrorCode { get; private set; }

        public DateTimeOffset? RetryAtUtc { get; private set; }

        public Task<LetterAnalysisWork?> ClaimNextAsync(
            string analysisRevision,
            DateTimeOffset nowUtc,
            TimeSpan leaseDuration,
            CancellationToken cancellationToken) =>
            Task.FromResult<LetterAnalysisWork?>(null);

        public Task<LetterAnalysisCommitOutcome> CompleteAsync(
            LetterAnalysisCompletion completion,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken)
        {
            Completion = completion;
            CompletionCount++;
            return Task.FromResult(LetterAnalysisCommitOutcome.Completed);
        }

        public Task<LetterAnalysisCommitOutcome> DiscardAsync(
            LetterAnalysisWork work,
            string reason,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken)
        {
            DiscardCount++;
            DiscardReason = reason;
            return Task.FromResult(LetterAnalysisCommitOutcome.Discarded);
        }

        public Task<LetterAnalysisCommitOutcome> ScheduleRetryAsync(
            LetterAnalysisWork work,
            string safeErrorCode,
            DateTimeOffset? retryAtUtc,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken)
        {
            LastSafeErrorCode = safeErrorCode;
            RetryAtUtc = retryAtUtc;
            return Task.FromResult(retryAtUtc.HasValue
                ? LetterAnalysisCommitOutcome.RetryScheduled
                : LetterAnalysisCommitOutcome.Blocked);
        }

        public Task<int> ReopenBlockedAsync(string analysisRevision, CancellationToken cancellationToken) =>
            Task.FromResult(0);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
