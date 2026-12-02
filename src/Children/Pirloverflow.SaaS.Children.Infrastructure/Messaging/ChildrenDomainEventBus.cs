using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Muflone;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class ChildrenDomainEventBus(ILogger<ChildrenDomainEventBus>? logger = null) : IEventBus
{
    private readonly Channel<bool> _available = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
            SingleWriter = false
        });

    public Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class, IEvent
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (message is LetterRegistered)
        {
            if (!_available.Writer.TryWrite(true))
            {
                logger?.LogWarning("The Children event recovery signal could not be queued.");
            }

            return Task.CompletedTask;
        }

        var runtimeType = message.GetType().Name;
        logger?.LogWarning(
            "Children received unsupported domain event type {EventType}; durable recovery remains active.",
            runtimeType);
        return Task.CompletedTask;
    }

    public async Task<bool> WaitForSignalAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        if (_available.Reader.TryRead(out _))
        {
            return true;
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            _ = await _available.Reader.ReadAsync(timeoutSource.Token);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
