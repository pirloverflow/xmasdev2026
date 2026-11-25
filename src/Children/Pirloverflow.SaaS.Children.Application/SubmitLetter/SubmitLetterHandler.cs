using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Pirloverflow.SaaS.Children.Application.Diagnostics;
using Muflone;
using Muflone.Core;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed class SubmitLetterHandler(
    ISubmissionStore store,
    ISubmissionEventSerializer serializer,
    TimeProvider timeProvider,
    ILogger<SubmitLetterHandler>? logger = null)
{
    public async Task<SubmissionResult> HandleAsync(
        Guid requestId,
        SubmitLetterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = SubmissionDiagnostics.StartSubmission(requestId);

        var existing = await store.FindByRequestIdAsync(requestId, cancellationToken);
        if (existing is not null)
        {
            return SubmissionDiagnostics.Complete(activity, Matches(existing, request)
                ? new SubmissionResult(
                    SubmissionResultKind.Replay,
                    requestId,
                    existing.LetterId,
                    null,
                    existing.SubmittedAtUtc)
                : new SubmissionResult(SubmissionResultKind.Conflict, requestId, null, null, null), logger);
        }

        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return SubmissionDiagnostics.Complete(
                activity,
                new SubmissionResult(SubmissionResultKind.Invalid, requestId, null, null, null, errors),
                logger);
        }

        var submittedAtUtc = timeProvider.GetUtcNow();
        var letterValue = Guid.NewGuid();
        var letterId = new LetterId(letterValue.ToString());
        var eventId = Guid.NewGuid();
        var letter = Letter.Submit(
            letterId,
            request.ChildName,
            request.ChildEmail,
            request.Text,
            submittedAtUtc);

        SerializedIntegrationEvent serializedEvent;
        try
        {
            serializedEvent = serializer.Serialize(new ChildrenLetterSubmittedV1(
                eventId,
                submittedAtUtc,
                letterValue,
                requestId,
                new ChildrenLetterSubmittedData(request.ChildName, request.ChildEmail, request.Text)));
        }
        catch (IntegrationEventTooLargeException)
        {
            return SubmissionDiagnostics.Complete(
                activity,
                new SubmissionResult(SubmissionResultKind.TooLarge, requestId, null, null, null),
                logger);
        }

        var outcome = await store.CommitAsync(
            new SubmissionCommit(
                requestId,
                letter.LetterId,
                eventId,
                letter.ChildName,
                letter.ChildEmail,
                letter.OriginalText,
                letter.SubmittedAtUtc,
                letter.Version,
                serializedEvent.PayloadUtf8,
                serializedEvent.TraceParent,
                serializedEvent.TraceState),
            cancellationToken);

        if (outcome == SubmissionCommitOutcome.Registered)
        {
            ((IAggregate)letter).ClearUncommittedEvents();
        }

        if (outcome == SubmissionCommitOutcome.Replay)
        {
            var winner = await store.FindByRequestIdAsync(requestId, cancellationToken);
            return SubmissionDiagnostics.Complete(activity, winner is null
                ? new SubmissionResult(SubmissionResultKind.Unknown, requestId, null, null, null)
                : new SubmissionResult(
                    SubmissionResultKind.Replay,
                    requestId,
                    winner.LetterId,
                    null,
                    winner.SubmittedAtUtc), logger);
        }

        return SubmissionDiagnostics.Complete(activity, new SubmissionResult(
            outcome switch
            {
                SubmissionCommitOutcome.Registered => SubmissionResultKind.Registered,
                SubmissionCommitOutcome.Replay => SubmissionResultKind.Replay,
                SubmissionCommitOutcome.Conflict => SubmissionResultKind.Conflict,
                SubmissionCommitOutcome.RolledBack => SubmissionResultKind.RolledBack,
                _ => SubmissionResultKind.Unknown
            },
            requestId,
            outcome == SubmissionCommitOutcome.Registered ? letter.LetterId : null,
            outcome == SubmissionCommitOutcome.Registered ? eventId : null,
            outcome == SubmissionCommitOutcome.Registered ? submittedAtUtc : null), logger);
    }

    private static bool Matches(StoredSubmission existing, SubmitLetterRequest request) =>
        string.Equals(existing.ChildName, request.ChildName, StringComparison.Ordinal)
        && string.Equals(existing.ChildEmail, request.ChildEmail, StringComparison.Ordinal)
        && string.Equals(existing.OriginalText, request.Text, StringComparison.Ordinal);

    private static Dictionary<string, string[]> Validate(SubmitLetterRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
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
