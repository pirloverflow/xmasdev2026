using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.Diagnostics;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

public sealed class AnalyzeLetterHandler(
    ILetterWishAnalyzer analyzer,
    ILetterAnalysisWorkStore workStore,
    IIntegrationEventSerializer serializer,
    TimeProvider timeProvider,
    LetterAnalysisRetryPolicy retryPolicy)
{
    private const int MaximumPayloadBytes = 128 * 1024;

    public async Task<LetterAnalysisCommitOutcome> HandleAsync(
        LetterAnalysisWork work,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);

        using var activity = LetterProcessDiagnostics.Start(
            LetterProcessStage.Analysis,
            work.RequestId,
            work.LetterId,
            work.PlannedIntegrationEventId,
            work.AnalysisRevision);

        var result = await analyzer.AnalyzeAsync(work.OriginalText, cancellationToken);
        var nowUtc = timeProvider.GetUtcNow();
        switch (result.Outcome)
        {
            case WishAnalysisOutcome.Success:
                return await HandleSuccessAsync(work, result.Wishes, nowUtc, activity, cancellationToken);

            case WishAnalysisOutcome.TransientFailure:
                var retryAtUtc = retryPolicy.GetNextRetryAtUtc(work.AttemptCount, nowUtc, result.RetryAfter);
                if (retryAtUtc is null)
                {
                    return await BlockAsync(
                        work,
                        "analysis_retry_budget_exhausted",
                        nowUtc,
                        activity,
                        cancellationToken);
                }

                var transientErrorCode = result.SafeErrorCode ?? "analysis_transient_failure";
                LetterProcessDiagnostics.RecordSafeError(activity, transientErrorCode);
                LetterProcessDiagnostics.RecordOutcome(LetterProcessStage.Analysis, "retry_scheduled");
                return await workStore.ScheduleRetryAsync(
                    work,
                    transientErrorCode,
                    retryAtUtc,
                    nowUtc,
                    cancellationToken);

            case WishAnalysisOutcome.Refusal:
                return await BlockAsync(
                    work,
                    result.SafeErrorCode ?? "analysis_refusal",
                    nowUtc,
                    activity,
                    cancellationToken);

            case WishAnalysisOutcome.InvalidOutput:
            default:
                return await BlockAsync(
                    work,
                    result.SafeErrorCode ?? "analysis_invalid_output",
                    nowUtc,
                    activity,
                    cancellationToken);
        }
    }

    private async Task<LetterAnalysisCommitOutcome> HandleSuccessAsync(
        LetterAnalysisWork work,
        IReadOnlyList<AnalyzedWish> wishes,
        DateTimeOffset nowUtc,
        System.Diagnostics.Activity? activity,
        CancellationToken cancellationToken)
    {
        var validation = new WishEvidenceValidator().Validate(work.LetterId, work.OriginalText, wishes);
        if (!validation.IsValid)
        {
            return await BlockAsync(
                work,
                validation.SafeErrorCode ?? "invalid_wish_evidence",
                nowUtc,
                activity,
                cancellationToken);
        }

        if (validation.Wishes.Count == 0)
        {
            LetterProcessDiagnostics.RecordOutcome(LetterProcessStage.Analysis, "discarded");
            return await workStore.DiscardAsync(work, "no_explicit_wishes", nowUtc, cancellationToken);
        }

        var integrationEvent = new ChildrenLetterSubmittedV2(
            work.PlannedIntegrationEventId,
            nowUtc,
            new ChildrenRegistrationV2(
                work.LetterId,
                work.RequestId,
                work.ChildReference,
                work.SeasonYear,
                work.ChildName,
                work.ChildEmail,
                work.OriginalText,
                validation.Wishes
                    .Select(wish => new RegisteredWishV2(
                        wish.WishId,
                        wish.Ordinal,
                        wish.OriginalText,
                        wish.OriginalQuantityText))
                    .ToArray()),
            work.TraceParent,
            work.TraceState);
        var serialized = serializer.Serialize(integrationEvent);
        if (serialized.PayloadUtf8.Length > MaximumPayloadBytes)
        {
            return await BlockAsync(
                work,
                "integration_payload_too_large",
                nowUtc,
                activity,
                cancellationToken);
        }

        LetterProcessDiagnostics.RecordOutcome(LetterProcessStage.Analysis, "completed");
        return await workStore.CompleteAsync(
            new LetterAnalysisCompletion(
                work,
                validation.Wishes,
                nowUtc,
                serialized.PayloadUtf8,
                serialized.TraceParent,
                serialized.TraceState),
            nowUtc,
            cancellationToken);
    }

    private async Task<LetterAnalysisCommitOutcome> BlockAsync(
        LetterAnalysisWork work,
        string safeErrorCode,
        DateTimeOffset nowUtc,
        System.Diagnostics.Activity? activity,
        CancellationToken cancellationToken)
    {
        LetterProcessDiagnostics.RecordSafeError(activity, safeErrorCode);
        LetterProcessDiagnostics.RecordOutcome(LetterProcessStage.Analysis, "blocked");
        return await workStore.ScheduleRetryAsync(work, safeErrorCode, null, nowUtc, cancellationToken);
    }
}
