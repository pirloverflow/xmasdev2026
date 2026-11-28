using System.Text;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class StreamingAdapterTests
{
    [Fact]
    public async Task Forwards_original_utf8_before_checkpoint_and_waits_for_incomplete_segments()
    {
        var fixture = CesTestEventFactory.Create();
        var segments = CesTestEventFactory.Split(fixture.CesData, "group");
        var forwarder = new FakeForwarder();
        var coordinator = CreateCoordinator(forwarder);
        var checkpointed = new List<long>();

        foreach (var segment in segments)
        {
            await coordinator.ProcessAsync(
                segment,
                _ =>
                {
                    Assert.NotEmpty(forwarder.Events);
                    checkpointed.Add(segment.SequenceNumber);
                    return Task.CompletedTask;
                },
                CancellationToken.None);
        }

        Assert.Single(forwarder.Events);
        Assert.Equal(fixture.Event.EventId, forwarder.Events[0].EventId);
        Assert.Equal(Encoding.UTF8.GetBytes(fixture.PayloadJson), forwarder.Events[0].PayloadUtf8);
        Assert.Equal(new[] { segments[^1].SequenceNumber }, checkpointed);
    }

    [Fact]
    public async Task Send_failure_does_not_checkpoint_and_retry_forwards_same_event_id()
    {
        var fixture = CesTestEventFactory.Create();
        var segment = CesTestEventFactory.Segment("single", 0, true, fixture.CesData, 200);
        var forwarder = new FakeForwarder { FailNext = true };
        var coordinator = CreateCoordinator(forwarder);
        var checkpointCount = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.ProcessAsync(
                segment,
                _ =>
                {
                    checkpointCount++;
                    return Task.CompletedTask;
                },
                CancellationToken.None));

        Assert.Equal(0, checkpointCount);
        Assert.Equal(199, coordinator.Progress.LastSafeSequenceNumber);

        await coordinator.ProcessAsync(
            segment,
            _ =>
            {
                checkpointCount++;
                return Task.CompletedTask;
            },
            CancellationToken.None);

        Assert.Equal(2, forwarder.Attempts.Count);
        Assert.Single(forwarder.Events);
        Assert.All(forwarder.Attempts, sent => Assert.Equal(fixture.Event.EventId, sent.EventId));
        Assert.Equal(1, checkpointCount);
    }

    [Fact]
    public async Task Contiguous_progress_never_advances_past_an_unresolved_gap()
    {
        var progress = new PartitionForwardingProgress();
        progress.Receive(40);
        progress.Receive(41);

        Assert.Equal(39, progress.ResolveContiguousThrough(41));
        Assert.Equal(41, progress.ResolveContiguousThrough(40));

        var fixture = CesTestEventFactory.Create();
        var segment = CesTestEventFactory.Segment("checkpoint", 0, true, fixture.CesData, 90);
        var forwarder = new FakeForwarder();
        var coordinator = CreateCoordinator(forwarder);
        var checkpointCount = 0;
        await coordinator.ProcessAsync(
            segment,
            _ =>
            {
                checkpointCount++;
                return Task.CompletedTask;
            },
            CancellationToken.None);
        Assert.Equal(1, checkpointCount);
    }

    [Fact]
    public async Task Crash_after_send_before_checkpoint_allows_duplicate_of_the_same_event()
    {
        var fixture = CesTestEventFactory.Create();
        var segment = CesTestEventFactory.Segment("crash", 0, true, fixture.CesData, 300);
        var forwarder = new FakeForwarder();
        var firstRun = CreateCoordinator(forwarder);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            firstRun.ProcessAsync(
                segment,
                _ => throw new InvalidOperationException("simulated checkpoint failure"),
                CancellationToken.None));
        Assert.Single(forwarder.Events);

        var restarted = CreateCoordinator(forwarder);
        await restarted.ProcessAsync(segment, _ => Task.CompletedTask, CancellationToken.None);

        Assert.Equal(2, forwarder.Events.Count);
        Assert.Equal(forwarder.Events[0].EventId, forwarder.Events[1].EventId);
        Assert.Equal(forwarder.Events[0].PayloadUtf8, forwarder.Events[1].PayloadUtf8);
    }

    [Fact]
    public async Task Ownership_loss_during_forwarding_never_checkpoints_the_incomplete_partition()
    {
        var fixture = CesTestEventFactory.Create();
        var forwarder = new FakeForwarder();
        var coordinator = CreateCoordinator(forwarder);
        var checkpointCount = 0;
        using var ownershipLost = new CancellationTokenSource();

        Assert.Null(await coordinator.ProcessAsync(
            CesTestEventFactory.Segment("ownership", 0, false, fixture.CesData[..10], 401),
            _ =>
            {
                checkpointCount++;
                return Task.CompletedTask;
            },
            CancellationToken.None));

        await ownershipLost.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            coordinator.ProcessAsync(
                CesTestEventFactory.Segment("ownership", 1, true, fixture.CesData[10..], 402),
                _ =>
                {
                    checkpointCount++;
                    return Task.CompletedTask;
                },
                ownershipLost.Token));

        Assert.Empty(forwarder.Events);
        Assert.Equal(0, checkpointCount);
    }

    private static CesPartitionForwardingCoordinator CreateCoordinator(FakeForwarder forwarder) =>
        new(
            new CesChangeEventReassembler(),
            new CesApplicationEventReader("saas"),
            new PartitionForwardingProgress(),
            forwarder);

    private sealed class FakeForwarder : IApplicationEventForwarder
    {
        public List<CesApplicationEvent> Events { get; } = [];

        public List<CesApplicationEvent> Attempts { get; } = [];

        public bool FailNext { get; set; }

        public Task ForwardAsync(CesApplicationEvent applicationEvent, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Attempts.Add(applicationEvent);
            if (FailNext)
            {
                FailNext = false;
                throw new InvalidOperationException("simulated send failure");
            }

            Events.Add(applicationEvent);
            return Task.CompletedTask;
        }
    }
}
