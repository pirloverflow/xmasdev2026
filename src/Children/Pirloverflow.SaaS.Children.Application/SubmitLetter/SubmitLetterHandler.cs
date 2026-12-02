using System.Diagnostics;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Muflone;
using Muflone.Persistence;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.Diagnostics;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed class SubmitLetterHandler(
    IRepository repository,
    ILetterRegistrationLookup lookup,
    ILetterRegistrationReadiness readiness,
    TimeProvider timeProvider,
    int seasonYear,
    ILogger<SubmitLetterHandler>? logger = null)
{
    private const int MaximumDomainPayloadBytes = 128 * 1024;

    public async Task<SubmissionResult> HandleAsync(
        Guid requestId,
        SubmitLetterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = LetterProcessDiagnostics.Start(LetterProcessStage.Registration, requestId);

        var requestBodyHash = LetterRequestBodyHash.Compute(
            request.ChildName,
            request.ChildEmail,
            request.Text);
        var errors = Validate(requestId, request);
        if (requestId == Guid.Empty)
        {
            return Complete(
                activity,
                new SubmissionResult(SubmissionResultKind.Invalid, requestId, null, null, null, errors));
        }

        var existing = await lookup.FindByRequestIdAsync(requestId, cancellationToken);
        if (existing is not null)
        {
            return Complete(activity, Matches(existing, requestBodyHash, request)
                ? Replay(existing)
                : new SubmissionResult(SubmissionResultKind.Conflict, requestId, null, null, null));
        }

        if (errors.Count > 0)
        {
            return Complete(
                activity,
                new SubmissionResult(SubmissionResultKind.Invalid, requestId, null, null, null, errors));
        }

        var submittedAtUtc = timeProvider.GetUtcNow();
        var letterValue = Guid.NewGuid();
        var letterId = new LetterId(letterValue.ToString("D"));
        var childReference = Guid.NewGuid();
        var letter = Letter.Register(
            letterId,
            requestId,
            childReference,
            seasonYear,
            request.ChildName,
            request.ChildEmail,
            request.Text,
            submittedAtUtc);
        var registered = ((IAggregate)letter).GetUncommittedEvents()
            .Cast<object>()
            .Single() as LetterRegistered
            ?? throw new InvalidOperationException("The letter registration did not produce its domain event.");
        if (LetterRegistrationPayload.Serialize(registered).Length > MaximumDomainPayloadBytes)
        {
            return Complete(
                activity,
                new SubmissionResult(SubmissionResultKind.TooLarge, requestId, null, null, null));
        }

        if (!await readiness.IsReadyAsync(cancellationToken))
        {
            return Complete(
                activity,
                new SubmissionResult(SubmissionResultKind.RolledBack, requestId, null, null, null));
        }

        try
        {
            await repository.SaveAsync((IAggregate)letter, requestId, cancellationToken);
            return Complete(
                activity,
                new SubmissionResult(
                    SubmissionResultKind.Registered,
                    requestId,
                    letter.LetterId,
                    null,
                    letter.SubmittedAtUtc));
        }
        catch (LetterRegistrationPersistenceException exception)
        {
            var failure = exception.Failure;
            LetterRegistrationReceipt? winner;
            try
            {
                winner = await lookup.FindByRequestIdAsync(requestId, cancellationToken);
            }
            catch (LetterRegistrationLookupException)
            {
                winner = null;
                failure = LetterRegistrationWriteFailure.Unknown;
            }

            if (winner is not null)
            {
                if (!Matches(winner, requestBodyHash, request))
                {
                    return Complete(
                        activity,
                        new SubmissionResult(SubmissionResultKind.Conflict, requestId, null, null, null));
                }

                if (winner.LetterId == letterValue && winner.DomainEventId == registered.MessageId)
                {
                    return Complete(
                        activity,
                        new SubmissionResult(
                            SubmissionResultKind.Registered,
                            requestId,
                            letter.LetterId,
                            null,
                            letter.SubmittedAtUtc));
                }

                return Complete(activity, Replay(winner));
            }

            var failureKind = failure == LetterRegistrationWriteFailure.RollbackCandidate
                ? SubmissionResultKind.RolledBack
                : SubmissionResultKind.Unknown;
            return Complete(
                activity,
                new SubmissionResult(failureKind, requestId, null, null, null));
        }

    }

    private SubmissionResult Complete(Activity? activity, SubmissionResult result)
    {
        activity?.SetTag("children.submission.outcome", result.Kind.ToString());
        if (result.LetterId is { } letterId)
        {
            activity?.SetTag("children.letter_id", letterId.Value);
        }

        LetterProcessDiagnostics.RecordOutcome(
            LetterProcessStage.Registration,
            result.Kind.ToString().ToLowerInvariant());
        logger?.LogInformation(
            "Children letter registration completed with outcome {Outcome}. RequestId {RequestId}; LetterId {LetterId}.",
            result.Kind,
            result.RequestId,
            result.LetterId?.Value);
        return result;
    }

    private static SubmissionResult Replay(LetterRegistrationReceipt existing) => new(
        SubmissionResultKind.Replay,
        existing.RequestId,
        new LetterId(existing.LetterId.ToString("D")),
        null,
        existing.SubmittedAtUtc);

    private static bool Matches(
        LetterRegistrationReceipt existing,
        string requestBodyHash,
        SubmitLetterRequest request) =>
        existing.RequestBodyHash is not null
            ? string.Equals(existing.RequestBodyHash, requestBodyHash, StringComparison.Ordinal)
            : string.Equals(existing.ChildName, request.ChildName, StringComparison.Ordinal)
                && string.Equals(existing.ChildEmail, request.ChildEmail, StringComparison.Ordinal)
                && string.Equals(existing.OriginalText, request.Text, StringComparison.Ordinal);

    private static Dictionary<string, string[]> Validate(Guid requestId, SubmitLetterRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (requestId == Guid.Empty)
        {
            errors["idempotencyKey"] = ["La chiave di invio non è valida."];
        }

        if (string.IsNullOrWhiteSpace(request.ChildName))
        {
            errors["childName"] = ["Il nome è obbligatorio."];
        }

        if (!IsValidEmail(request.ChildEmail))
        {
            errors["childEmail"] = ["Inserisci un indirizzo email valido."];
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            errors["text"] = ["Il testo della letterina è obbligatorio."];
        }

        return errors;
    }

    private static bool IsValidEmail(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && MailAddress.TryCreate(value, out var address)
        && string.Equals(address.Address, value, StringComparison.Ordinal);
}
