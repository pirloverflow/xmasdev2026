using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.RegisterLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class LetterRegisteredHandlerTests
{
    [Fact]
    public async Task Handle_validates_registration_and_hands_off_without_running_analysis()
    {
        var projection = new RecordingProjection();
        var handler = new LetterRegisteredHandler(projection);
        var registered = CreateRegistrationEvent();

        await handler.HandleAsync(registered, CancellationToken.None);

        Assert.Same(registered, projection.Handoff);
        Assert.Equal(1, projection.HandoffCount);
        Assert.Equal(0, projection.RebuildCount);
    }

    [Fact]
    public async Task Handle_rejects_inconsistent_event_identity_before_handoff()
    {
        var projection = new RecordingProjection();
        var handler = new LetterRegisteredHandler(projection);
        var registered = CreateRegistrationEvent();
        registered.Headers.CorrelationId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidDataException>(
            () => handler.HandleAsync(registered, CancellationToken.None));

        Assert.Equal(0, projection.HandoffCount);
    }

    [Fact]
    public async Task Handle_surfaces_projection_failures_for_recovery()
    {
        var projection = new RecordingProjection
        {
            Failure = new InvalidOperationException("Projection failure.")
        };
        var handler = new LetterRegisteredHandler(projection);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.HandleAsync(CreateRegistrationEvent(), CancellationToken.None));
        Assert.Equal(1, projection.HandoffCount);
    }

    private static LetterRegistered CreateRegistrationEvent() => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        new LetterId(Guid.NewGuid().ToString("D")),
        2026,
        "Synthetic",
        "synthetic@example.test",
        "Original letter",
        new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero),
        1);

    private sealed class RecordingProjection : ILetterRegistrationProjection
    {
        public LetterRegistered? Handoff { get; private set; }

        public int HandoffCount { get; private set; }

        public int RebuildCount { get; private set; }

        public Exception? Failure { get; init; }

        public Task HandoffAsync(LetterRegistered registered, CancellationToken cancellationToken)
        {
            HandoffCount++;
            Handoff = registered;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }

        public Task RebuildProjectionAsync(LetterRegistered registered, CancellationToken cancellationToken)
        {
            RebuildCount++;
            return Task.CompletedTask;
        }
    }
}
