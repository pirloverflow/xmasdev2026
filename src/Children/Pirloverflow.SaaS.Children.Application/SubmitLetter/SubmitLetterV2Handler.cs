using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed class SubmitLetterV2Handler(
    ISubmissionV2Store store,
    IIntegrationEventSerializer serializer,
    IEventHubsCapacityProbe capacityProbe,
    TimeProvider timeProvider)
{
    public async Task<SubmissionV2Result> HandleAsync(
        Guid requestId,
        SubmitLetterV2Request request,
        int seasonYear,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (requestId == Guid.Empty)
        {
            return SubmissionV2Result.Invalid(requestId);
        }

        if (!IsValid(request))
        {
            return SubmissionV2Result.Invalid(requestId);
        }

        var requestHash = ComputeRequestHash(request);
        var stored = await store.FindByRequestIdAsync(requestId, cancellationToken);
        if (stored is not null)
        {
            return stored.RequestBodyHash == requestHash
                ? SubmissionV2Result.Replay(stored.Receipt)
                : SubmissionV2Result.Conflict(requestId);
        }

        var letter = Letter.Register(
            requestId,
            seasonYear,
            request.ChildName,
            request.ChildEmail,
            request.OriginalText,
            request.Wishes.Select(wish => (wish.OriginalText, wish.OriginalQuantityText)));
        var submittedAtUtc = timeProvider.GetUtcNow();
        var integrationEvent = new ChildrenLetterSubmittedV2(
            Guid.NewGuid(),
            submittedAtUtc,
            new ChildrenRegistrationV2(
                letter.LetterId,
                letter.RequestId,
                letter.ChildReference,
                letter.SeasonYear,
                letter.ChildName,
                letter.ChildEmail,
                letter.OriginalText,
                letter.Wishes.Select(wish => new RegisteredWishV2(
                    wish.WishId,
                    wish.Ordinal,
                    wish.OriginalText,
                    wish.OriginalQuantityText)).ToArray()));
        var serialized = serializer.Serialize(integrationEvent);
        var probeResult = await capacityProbe.CheckAsync(serialized.PayloadUtf8, cancellationToken);
        if (probeResult == CapacityProbeResult.TooLarge)
        {
            return SubmissionV2Result.PayloadTooLarge(requestId);
        }

        if (probeResult == CapacityProbeResult.Unavailable)
        {
            return SubmissionV2Result.Unavailable(requestId);
        }

        var receipt = new SubmissionReceiptV2(
            requestId,
            letter.LetterId,
            letter.ChildReference,
            submittedAtUtc,
            letter.Wishes.Select(wish => new RegisteredWishReceiptV2(wish.WishId, wish.Ordinal)).ToArray());
        var outcome = await store.CommitAsync(new SubmissionV2Commit(
            requestHash,
            receipt,
            letter,
            integrationEvent.EventId,
            integrationEvent.OccurredAtUtc,
            serialized.PayloadUtf8,
            serialized.TraceParent,
            serialized.TraceState), cancellationToken);

        return outcome.Kind switch
        {
            SubmissionCommitOutcome.Registered => SubmissionV2Result.Accepted(receipt),
            SubmissionCommitOutcome.Replay => SubmissionV2Result.Replay(outcome.Receipt ?? receipt),
            SubmissionCommitOutcome.Conflict => SubmissionV2Result.Conflict(requestId),
            _ => SubmissionV2Result.Unavailable(requestId)
        };
    }

    private static bool IsValid(SubmitLetterV2Request request) =>
        !string.IsNullOrWhiteSpace(request.ChildName)
        && !string.IsNullOrWhiteSpace(request.ChildEmail)
        && new EmailAddressAttribute().IsValid(request.ChildEmail)
        && !string.IsNullOrWhiteSpace(request.OriginalText)
        && request.Wishes is { Count: > 0 }
        && request.Wishes.All(wish => !string.IsNullOrWhiteSpace(wish.OriginalText));

    private static string ComputeRequestHash(SubmitLetterV2Request request)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            request.ChildName,
            request.ChildEmail,
            request.OriginalText,
            Wishes = request.Wishes.Select(wish => new
            {
                wish.OriginalText,
                wish.OriginalQuantityText
            }).ToArray()
        });
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
}

public interface ISubmissionV2Store
{
    Task<StoredSubmissionV2?> FindByRequestIdAsync(Guid requestId, CancellationToken cancellationToken);

    Task<SubmissionV2CommitOutcome> CommitAsync(
        SubmissionV2Commit submission,
        CancellationToken cancellationToken);
}

public interface IEventHubsCapacityProbe
{
    Task<CapacityProbeResult> CheckAsync(
        ReadOnlyMemory<byte> payloadUtf8,
        CancellationToken cancellationToken);

    Task<CapacityProbeResult> CheckAsync(
        ReadOnlyMemory<byte> payloadUtf8,
        string partitionKey,
        CancellationToken cancellationToken) =>
        CheckAsync(payloadUtf8, cancellationToken);
}

public sealed record StoredSubmissionV2(string RequestBodyHash, SubmissionReceiptV2 Receipt);

public sealed record SubmissionV2Commit(
    string RequestBodyHash,
    SubmissionReceiptV2 Receipt,
    Letter Letter,
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    ReadOnlyMemory<byte> PayloadUtf8,
    string? TraceParent,
    string? TraceState);

public sealed record SubmissionV2CommitOutcome(
    SubmissionCommitOutcome Kind,
    SubmissionReceiptV2? Receipt = null);

public enum CapacityProbeResult
{
    Fits,
    TooLarge,
    Unavailable
}

public sealed record SubmissionV2Result(
    SubmissionV2ResultKind Kind,
    Guid RequestId,
    SubmissionReceiptV2? Receipt = null)
{
    public static SubmissionV2Result Accepted(SubmissionReceiptV2 receipt) =>
        new(SubmissionV2ResultKind.Accepted, receipt.RequestId, receipt);

    public static SubmissionV2Result Replay(SubmissionReceiptV2 receipt) =>
        new(SubmissionV2ResultKind.Replay, receipt.RequestId, receipt);

    public static SubmissionV2Result Invalid(Guid requestId) =>
        new(SubmissionV2ResultKind.Invalid, requestId);

    public static SubmissionV2Result Conflict(Guid requestId) =>
        new(SubmissionV2ResultKind.Conflict, requestId);

    public static SubmissionV2Result PayloadTooLarge(Guid requestId) =>
        new(SubmissionV2ResultKind.PayloadTooLarge, requestId);

    public static SubmissionV2Result Unavailable(Guid requestId) =>
        new(SubmissionV2ResultKind.Unavailable, requestId);
}

public enum SubmissionV2ResultKind
{
    Accepted,
    Replay,
    Invalid,
    Conflict,
    PayloadTooLarge,
    Unavailable
}
