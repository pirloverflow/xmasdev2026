using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.Infrastructure.Analysis;

public sealed class LetterAnalysisProcessor(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<ChildrenAnalysisOptions> options,
    LetterAnalysisRetryPolicy retryPolicy,
    TimeProvider timeProvider,
    ILogger<LetterAnalysisProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        string? activeRevision = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var currentOptions = options.CurrentValue;
                var revision = currentOptions.Revision
                    ?? throw new InvalidOperationException("Children analysis revision is required.");
                if (!string.Equals(activeRevision, revision, StringComparison.Ordinal))
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var workStore = scope.ServiceProvider.GetRequiredService<ILetterAnalysisWorkStore>();
                    var reopenedCount = await workStore.ReopenBlockedAsync(revision, stoppingToken);
                    logger.LogInformation(
                        "Children analysis revision {Revision} reopened {Count} blocked jobs.",
                        revision,
                        reopenedCount);
                    activeRevision = revision;
                }

                if (!await ProcessOneAsync(currentOptions, stoppingToken))
                {
                    await Task.Delay(
                        TimeSpan.FromSeconds(currentOptions.IdleDelaySeconds),
                        timeProvider,
                        stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogCritical(
                    "Children analysis processor stopped after {ErrorType}.",
                    exception.GetType().Name);
                throw;
            }
        }
    }

    private async Task<bool> ProcessOneAsync(
        ChildrenAnalysisOptions currentOptions,
        CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var workStore = services.GetRequiredService<ILetterAnalysisWorkStore>();
        var work = await workStore.ClaimNextAsync(
            currentOptions.Revision!,
            timeProvider.GetUtcNow(),
            TimeSpan.FromSeconds(currentOptions.LeaseSeconds),
            stoppingToken);
        if (work is null)
        {
            return false;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(currentOptions.TimeoutSeconds));
        try
        {
            var handler = services.GetRequiredService<AnalyzeLetterHandler>();
            var outcome = await handler.HandleAsync(work, timeout.Token);
            if (outcome == LetterAnalysisCommitOutcome.Unknown)
            {
                await ScheduleFailureAsync(workStore, work, "analysis_commit_unknown", stoppingToken);
            }
            else if (outcome is LetterAnalysisCommitOutcome.Completed
                or LetterAnalysisCommitOutcome.Discarded
                or LetterAnalysisCommitOutcome.Blocked
                or LetterAnalysisCommitOutcome.RetryScheduled)
            {
                logger.LogInformation(
                    "Children analysis job {DomainEventId} finished with outcome {Outcome}.",
                    work.DomainEventId,
                    outcome);
            }

            return true;
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            await ScheduleFailureAsync(workStore, work, "analysis_timeout", stoppingToken);
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Children analysis job {DomainEventId} failed with {ErrorType}; scheduling recovery.",
                work.DomainEventId,
                exception.GetType().Name);
            await ScheduleFailureAsync(workStore, work, "analysis_unhandled_failure", stoppingToken);
            return true;
        }
    }

    private async Task ScheduleFailureAsync(
        ILetterAnalysisWorkStore workStore,
        LetterAnalysisWork work,
        string safeErrorCode,
        CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow();
        var retryAtUtc = retryPolicy.GetNextRetryAtUtc(work.AttemptCount, nowUtc);
        if (retryAtUtc is null)
        {
            safeErrorCode = "analysis_retry_budget_exhausted";
        }

        var outcome = await workStore.ScheduleRetryAsync(
            work,
            safeErrorCode,
            retryAtUtc,
            nowUtc,
            cancellationToken);
        if (outcome is LetterAnalysisCommitOutcome.Unknown)
        {
            logger.LogError(
                "Children analysis job {DomainEventId} recovery outcome is unknown.",
                work.DomainEventId);
        }
    }
}
