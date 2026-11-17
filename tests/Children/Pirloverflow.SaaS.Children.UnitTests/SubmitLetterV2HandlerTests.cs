using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.UnitTests;

public sealed class SubmitLetterV2HandlerTests
{
    [Fact]
    public async Task Same_key_and_body_returns_original_receipt_before_capacity_preflight()
    {
        var store = new InMemorySubmissionStore();
        var probe = new CapacityProbe(CapacityProbeResult.Fits);
        var handler = new SubmitLetterV2Handler(store, new Serializer(), probe, TimeProvider.System);
        var requestId = Guid.NewGuid();
        var request = NewRequest();

        var first = await handler.HandleAsync(requestId, request, 2026, CancellationToken.None);
        var second = await handler.HandleAsync(requestId, request, 2026, CancellationToken.None);

        Assert.Equal(SubmissionV2ResultKind.Accepted, first.Kind);
        Assert.Equal(SubmissionV2ResultKind.Replay, second.Kind);
        Assert.Equal(first.Receipt, second.Receipt);
        Assert.Equal(1, probe.Calls);
        Assert.Equal(1, store.CommitCalls);
    }

    [Fact]
    public async Task New_registration_returns_explicit_capacity_outcomes_without_committing()
    {
        var store = new InMemorySubmissionStore();
        var probe = new CapacityProbe(CapacityProbeResult.TooLarge);
        var handler = new SubmitLetterV2Handler(store, new Serializer(), probe, TimeProvider.System);

        var result = await handler.HandleAsync(Guid.NewGuid(), NewRequest(), 2026, CancellationToken.None);

        Assert.Equal(SubmissionV2ResultKind.PayloadTooLarge, result.Kind);
        Assert.Equal(0, store.CommitCalls);
    }

    [Fact]
    public async Task Invalid_email_is_rejected_before_capacity_preflight_or_commit()
    {
        var store = new InMemorySubmissionStore();
        var probe = new CapacityProbe(CapacityProbeResult.Fits);
        var handler = new SubmitLetterV2Handler(store, new Serializer(), probe, TimeProvider.System);

        var result = await handler.HandleAsync(
            Guid.NewGuid(),
            NewRequest() with { ChildEmail = "not-an-email" },
            2026,
            CancellationToken.None);

        Assert.Equal(SubmissionV2ResultKind.Invalid, result.Kind);
        Assert.Equal(0, probe.Calls);
        Assert.Equal(0, store.CommitCalls);
    }

    private static SubmitLetterV2Request NewRequest() => new()
    {
        ChildName = "Synthetic",
        ChildEmail = "child@example.invalid",
        OriginalText = "Original",
        Wishes = [new RegisteredWishV2Request { OriginalText = "a train", OriginalQuantityText = "two?" }]
    };

    private sealed class Serializer : IIntegrationEventSerializer
    {
        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent) =>
            throw new NotSupportedException();

        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV2 integrationEvent) =>
            new(new byte[] { 1, 2, 3 }, null, null);
    }

    private sealed class CapacityProbe(CapacityProbeResult outcome) : IEventHubsCapacityProbe
    {
        public int Calls { get; private set; }

        public Task<CapacityProbeResult> CheckAsync(
            ReadOnlyMemory<byte> payloadUtf8,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(outcome);
        }
    }

    private sealed class InMemorySubmissionStore : ISubmissionV2Store
    {
        private StoredSubmissionV2? _stored;

        public int CommitCalls { get; private set; }

        public Task<StoredSubmissionV2?> FindByRequestIdAsync(Guid requestId, CancellationToken cancellationToken) =>
            Task.FromResult(_stored?.Receipt.RequestId == requestId ? _stored : null);

        public Task<SubmissionV2CommitOutcome> CommitAsync(
            SubmissionV2Commit submission,
            CancellationToken cancellationToken)
        {
            CommitCalls++;
            _stored = new StoredSubmissionV2(submission.RequestBodyHash, submission.Receipt);
            return Task.FromResult(new SubmissionV2CommitOutcome(
                SubmissionCommitOutcome.Registered,
                submission.Receipt));
        }
    }
}
