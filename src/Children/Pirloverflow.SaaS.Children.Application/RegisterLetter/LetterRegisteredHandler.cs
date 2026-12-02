using System.Diagnostics;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.RegisterLetter;

public sealed class LetterRegisteredHandler(
    ILetterRegistrationProjection projection,
    ILogger<LetterRegisteredHandler>? logger = null) : IDomainEventHandlerAsync<LetterRegistered>
{
    public void Dispose()
    {
    }

    public async Task HandleAsync(LetterRegistered registered, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registered);
        Validate(registered);

        try
        {
            await projection.HandoffAsync(registered, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogError(
                "Children registration handoff failed for DomainEventId {DomainEventId} with {ErrorType}.",
                registered.MessageId,
                exception.GetType().Name);
            throw;
        }
    }

    private static void Validate(LetterRegistered registered)
    {
        if (registered.MessageId == Guid.Empty
            || registered.RequestId == Guid.Empty
            || registered.ChildReference == Guid.Empty
            || !Guid.TryParse(registered.LetterId.Value, out var letterId)
            || letterId == Guid.Empty
            || registered.AggregateId.Value != registered.LetterId.Value
            || registered.Headers.CorrelationId != registered.RequestId
            || registered.StreamVersion != 1
            || registered.Version != 1
            || registered.SubmittedAtUtc.Offset != TimeSpan.Zero
            || string.IsNullOrWhiteSpace(registered.ChildName)
            || string.IsNullOrWhiteSpace(registered.ChildEmail)
            || !MailAddress.TryCreate(registered.ChildEmail, out var address)
            || !string.Equals(address.Address, registered.ChildEmail, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(registered.OriginalText))
        {
            throw new InvalidDataException("The letter registration event is invalid.");
        }

        var traceParent = registered.Headers.Customs.TryGetValue("TraceParent", out var parent) ? parent : null;
        var traceState = registered.Headers.Customs.TryGetValue("TraceState", out var state) ? state : null;
        if (traceParent is null)
        {
            if (traceState is not null)
            {
                throw new InvalidDataException("The letter registration trace metadata is invalid.");
            }

            return;
        }

        if (!ActivityContext.TryParse(traceParent, traceState, isRemote: true, out _))
        {
            throw new InvalidDataException("The letter registration trace metadata is invalid.");
        }
    }
}
