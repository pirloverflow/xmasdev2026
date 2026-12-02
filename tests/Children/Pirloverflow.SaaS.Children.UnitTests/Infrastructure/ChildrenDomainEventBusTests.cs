using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class ChildrenDomainEventBusTests
{
    [Fact]
    public async Task Publish_dispatches_by_runtime_type_even_when_the_generic_type_is_the_base_event()
    {
        var bus = new ChildrenDomainEventBus();
        DomainEvent registered = CreateRegistrationEvent();

        await bus.PublishAsync<DomainEvent>(registered, CancellationToken.None);

        Assert.True(await bus.WaitForSignalAsync(TimeSpan.FromMilliseconds(20), CancellationToken.None));
    }

    [Fact]
    public async Task Repeated_registration_events_coalesce_into_one_wakeup()
    {
        var bus = new ChildrenDomainEventBus();
        var registered = CreateRegistrationEvent();

        await bus.PublishAsync(registered, CancellationToken.None);
        await bus.PublishAsync(registered, CancellationToken.None);

        Assert.True(await bus.WaitForSignalAsync(TimeSpan.FromMilliseconds(20), CancellationToken.None));
        Assert.False(await bus.WaitForSignalAsync(TimeSpan.FromMilliseconds(10), CancellationToken.None));
    }

    private static LetterRegistered CreateRegistrationEvent() => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        new LetterId(Guid.NewGuid().ToString("D")),
        2026,
        "Synthetic",
        "synthetic@example.test",
        "Original letter",
        DateTimeOffset.UtcNow,
        1);
}
