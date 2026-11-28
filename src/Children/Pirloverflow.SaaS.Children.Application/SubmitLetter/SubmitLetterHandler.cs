using System.Diagnostics;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Muflone;
using Muflone.Core;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.Diagnostics;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed class SubmitLetterHandler(
    ILetterEventStore store,
    TimeProvider timeProvider,
    int seasonYear,
    ILogger<SubmitLetterHandler>? logger = null,
    string analysisRevision = "initial")
{
    public async Task<SubmissionResult> HandleAsync(
        Guid requestId,
        SubmitLetterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = LetterProcessDiagnostics.Start(LetterProcessStage.Registration, requestId);

        var requestBodyHash = ComputeRequestBodyHash(request);
        var existing = await store.FindByRequestIdAsync(requestId, cancellationToken);
        if (existing is not null)
        {
            return Complete(activity, Matches(existing, requestBodyHash, request)
                ? Replay(existing)
                : new SubmissionResult(SubmissionResultKind.Conflict, requestId, null, null, null));
        }

        var errors = Validate(requestId, request);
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
        if (((IAggregate)letter).GetUncommittedEvents().Cast<object>().Single() is not LetterRegistered)
        {
            throw new InvalidOperationException("The letter registration did not produce its domain event.");
        }

        var outcome = await store.CommitRegistrationAsync(
            new LetterRegistrationCommit(
                Guid.NewGuid(),
                letterValue,
                requestId,
                childReference,
                seasonYear,
                letter.ChildName,
                letter.ChildEmail,
                letter.OriginalText,
                submittedAtUtc,
                Guid.NewGuid(),
                requestBodyHash,
                Activity.Current?.Id,
                Activity.Current?.TraceStateString,
                analysisRevision),
            cancellationToken);

        if (outcome == LetterRegistrationCommitOutcome.Registered)
        {
            ((IAggregate)letter).ClearUncommittedEvents();
            return Complete(
                activity,
                new SubmissionResult(
                    SubmissionResultKind.Registered,
                    requestId,
                    letter.LetterId,
                    null,
                    letter.SubmittedAtUtc));
        }

        if (outcome is LetterRegistrationCommitOutcome.Replay or LetterRegistrationCommitOutcome.Unknown)
        {
            var winner = await store.FindByRequestIdAsync(requestId, cancellationToken);
            if (winner is not null)
            {
                if (!Matches(winner, requestBodyHash, request))
                {
                    return Complete(
                        activity,
                        new SubmissionResult(SubmissionResultKind.Conflict, requestId, null, null, null));
                }

                return Complete(activity, Replay(winner));
            }
        }

        return Complete(activity, new SubmissionResult(
            outcome switch
            {
                LetterRegistrationCommitOutcome.Conflict => SubmissionResultKind.Conflict,
                LetterRegistrationCommitOutcome.RolledBack => SubmissionResultKind.RolledBack,
                LetterRegistrationCommitOutcome.TooLarge => SubmissionResultKind.TooLarge,
                _ => SubmissionResultKind.Unknown
            },
            requestId,
            null,
            null,
            null));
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

    private static string ComputeRequestBodyHash(SubmitLetterRequest request)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new RequestBody(request.ChildName, request.ChildEmail, request.Text));
        return Convert.ToHexString(SHA256.HashData(payload));
    }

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

    private sealed record RequestBody(string ChildName, string ChildEmail, string Text);
}
