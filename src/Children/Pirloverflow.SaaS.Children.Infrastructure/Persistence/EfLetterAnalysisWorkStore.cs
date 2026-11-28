using System.Data.Common;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class EfLetterAnalysisWorkStore(
    IDbContextFactory<ChildrenDbContext> contextFactory) : ILetterAnalysisWorkStore
{
    private const int MaximumPayloadBytes = 128 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public async Task<LetterAnalysisWork?> ClaimNextAsync(
        string analysisRevision,
        DateTimeOffset nowUtc,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(analysisRevision);
        ValidateUtc(nowUtc, nameof(nowUtc));
        if (leaseDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(leaseDuration));
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var candidateId = await context.LetterAnalysisJobs
            .AsNoTracking()
            .Where(job => IsClaimable(job, nowUtc))
            .OrderBy(job => job.NextAttemptAtUtc ?? job.LeaseUntilUtc)
            .Select(job => (Guid?)job.DomainEventId)
            .FirstOrDefaultAsync(cancellationToken);
        if (candidateId is null)
        {
            return null;
        }

        var leaseId = Guid.NewGuid();
        var leaseUntilUtc = nowUtc + leaseDuration;
        var claimed = await context.LetterAnalysisJobs
            .Where(job => job.DomainEventId == candidateId.Value
                && IsClaimable(job, nowUtc))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(job => job.State, "Leased")
                .SetProperty(job => job.AnalysisRevision, analysisRevision)
                .SetProperty(job => job.AttemptCount, job => job.AttemptCount + 1)
                .SetProperty(job => job.NextAttemptAtUtc, (DateTimeOffset?)null)
                .SetProperty(job => job.LeaseId, (Guid?)leaseId)
                .SetProperty(job => job.LeaseUntilUtc, (DateTimeOffset?)leaseUntilUtc),
                cancellationToken);
        if (claimed == 0)
        {
            return null;
        }

        var work = await (
            from job in context.LetterAnalysisJobs.AsNoTracking()
            join letter in context.Letters.AsNoTracking() on job.LetterId equals letter.LetterId
            join domainEvent in context.DomainEvents.AsNoTracking() on job.DomainEventId equals domainEvent.DomainEventId
            where job.DomainEventId == candidateId.Value
                && job.LeaseId == leaseId
            select new
            {
                job.DomainEventId,
                job.LetterId,
                domainEvent.RequestId,
                letter.ChildReference,
                letter.SeasonYear,
                letter.ChildName,
                letter.ChildEmail,
                letter.OriginalText,
                letter.SubmittedAtUtc,
                job.PlannedIntegrationEventId,
                job.AnalysisRevision,
                job.AttemptCount,
                job.LeaseId,
                job.LeaseUntilUtc,
                job.RowVersion,
                domainEvent.TraceParent,
                domainEvent.TraceState
            }).SingleOrDefaultAsync(cancellationToken);

        if (work is null
            || work.ChildReference is null
            || work.SeasonYear is null
            || work.LeaseId is null
            || work.LeaseUntilUtc is null)
        {
            throw new InvalidOperationException("The claimed Children analysis job is missing registration data.");
        }

        return new LetterAnalysisWork(
            work.DomainEventId,
            work.LetterId,
            work.RequestId,
            work.ChildReference.Value,
            work.SeasonYear.Value,
            work.ChildName,
            work.ChildEmail,
            work.OriginalText,
            work.SubmittedAtUtc,
            work.PlannedIntegrationEventId,
            work.AnalysisRevision,
            work.AttemptCount,
            work.LeaseId.Value,
            work.LeaseUntilUtc.Value,
            work.RowVersion,
            work.TraceParent,
            work.TraceState);
    }

    public async Task<LetterAnalysisCommitOutcome> CompleteAsync(
        LetterAnalysisCompletion completion,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(completion);
        ValidateUtc(nowUtc, nameof(nowUtc));
        ValidateCompletion(completion, nowUtc);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var job = await context.LetterAnalysisJobs
            .SingleOrDefaultAsync(record => record.DomainEventId == completion.Work.DomainEventId, cancellationToken);
        if (job is null || !OwnsLiveLease(job, completion.Work, nowUtc))
        {
            return LetterAnalysisCommitOutcome.LeaseLost;
        }

        context.RegisteredWishes.AddRange(completion.Wishes.Select(wish => new RegisteredWishRecord
        {
            WishId = wish.WishId,
            LetterId = wish.LetterId,
            Ordinal = wish.Ordinal,
            OriginalText = wish.OriginalText,
            OriginalQuantityText = wish.OriginalQuantityText
        }));
        context.IntegrationEvents.Add(new IntegrationEventRecord
        {
            EventId = completion.Work.PlannedIntegrationEventId,
            LetterId = completion.Work.LetterId,
            RequestId = completion.Work.RequestId,
            EventType = ChildrenLetterSubmittedV2.EventType,
            OccurredAtUtc = completion.IntegrationEventOccurredAtUtc,
            PayloadJson = StrictUtf8.GetString(completion.PayloadUtf8.Span),
            TraceParent = completion.TraceParent,
            TraceState = completion.TraceState
        });
        job.State = "Completed";
        job.LeaseId = null;
        job.LeaseUntilUtc = null;
        job.NextAttemptAtUtc = null;
        job.LastErrorCode = null;
        job.DiscardReason = null;
        job.CompletedAtUtc = nowUtc;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            return await ResolveOutcomeAsync(
                completion.Work.DomainEventId,
                completion.Work.PlannedIntegrationEventId,
                "Completed",
                cancellationToken);
        }

        try
        {
            await transaction.CommitAsync(cancellationToken);
            return LetterAnalysisCommitOutcome.Completed;
        }
        catch (DbException)
        {
            await transaction.DisposeAsync();
            return await ResolveOutcomeAsync(
                completion.Work.DomainEventId,
                completion.Work.PlannedIntegrationEventId,
                "Completed",
                cancellationToken);
        }
    }

    public async Task<LetterAnalysisCommitOutcome> DiscardAsync(
        LetterAnalysisWork work,
        string reason,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        ValidateUtc(nowUtc, nameof(nowUtc));
        if (!string.Equals(reason, "no_explicit_wishes", StringComparison.Ordinal))
        {
            throw new ArgumentException("Only no_explicit_wishes is a supported discard reason.", nameof(reason));
        }

        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            var affected = await LiveLeaseQuery(context, work, nowUtc)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(job => job.State, "Discarded")
                    .SetProperty(job => job.LeaseId, (Guid?)null)
                    .SetProperty(job => job.LeaseUntilUtc, (DateTimeOffset?)null)
                    .SetProperty(job => job.NextAttemptAtUtc, (DateTimeOffset?)null)
                    .SetProperty(job => job.LastErrorCode, (string?)null)
                    .SetProperty(job => job.DiscardReason, reason)
                    .SetProperty(job => job.CompletedAtUtc, (DateTimeOffset?)nowUtc),
                    cancellationToken);
            return affected == 1
                ? LetterAnalysisCommitOutcome.Discarded
                : LetterAnalysisCommitOutcome.LeaseLost;
        }
        catch (DbException)
        {
            return await ResolveOutcomeAsync(
                work.DomainEventId,
                work.PlannedIntegrationEventId,
                "Discarded",
                cancellationToken);
        }
    }

    public async Task<LetterAnalysisCommitOutcome> ScheduleRetryAsync(
        LetterAnalysisWork work,
        string safeErrorCode,
        DateTimeOffset? retryAtUtc,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentException.ThrowIfNullOrWhiteSpace(safeErrorCode);
        ValidateUtc(nowUtc, nameof(nowUtc));
        if (retryAtUtc is { } retryAt)
        {
            ValidateUtc(retryAt, nameof(retryAtUtc));
            if (retryAt <= nowUtc)
            {
                throw new ArgumentOutOfRangeException(nameof(retryAtUtc), "Retry time must be in the future.");
            }
        }

        var state = retryAtUtc.HasValue ? "RetryWaiting" : "Blocked";
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            var affected = await LiveLeaseQuery(context, work, nowUtc)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(job => job.State, state)
                    .SetProperty(job => job.LeaseId, (Guid?)null)
                    .SetProperty(job => job.LeaseUntilUtc, (DateTimeOffset?)null)
                    .SetProperty(job => job.NextAttemptAtUtc, retryAtUtc)
                    .SetProperty(job => job.LastErrorCode, safeErrorCode)
                    .SetProperty(job => job.DiscardReason, (string?)null)
                    .SetProperty(job => job.CompletedAtUtc, (DateTimeOffset?)null),
                    cancellationToken);
            return affected == 1
                ? retryAtUtc.HasValue
                    ? LetterAnalysisCommitOutcome.RetryScheduled
                    : LetterAnalysisCommitOutcome.Blocked
                : LetterAnalysisCommitOutcome.LeaseLost;
        }
        catch (DbException)
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            var current = await context.LetterAnalysisJobs
                .AsNoTracking()
                .SingleOrDefaultAsync(job => job.DomainEventId == work.DomainEventId, cancellationToken);
            if (current is not null
                && current.State == state
                && current.LastErrorCode == safeErrorCode
                && current.NextAttemptAtUtc == retryAtUtc)
            {
                return retryAtUtc.HasValue
                    ? LetterAnalysisCommitOutcome.RetryScheduled
                    : LetterAnalysisCommitOutcome.Blocked;
            }

            return LetterAnalysisCommitOutcome.Unknown;
        }
    }

    public async Task<int> ReopenBlockedAsync(
        string analysisRevision,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(analysisRevision);
        if (analysisRevision.Length > 128)
        {
            throw new ArgumentOutOfRangeException(nameof(analysisRevision));
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.LetterAnalysisJobs
            .Where(job => job.State == "Blocked" && job.AnalysisRevision != analysisRevision)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(job => job.State, "Pending")
                .SetProperty(job => job.AnalysisRevision, analysisRevision)
                .SetProperty(job => job.AttemptCount, 0)
                .SetProperty(job => job.NextAttemptAtUtc, (DateTimeOffset?)null)
                .SetProperty(job => job.LeaseId, (Guid?)null)
                .SetProperty(job => job.LeaseUntilUtc, (DateTimeOffset?)null)
                .SetProperty(job => job.LastErrorCode, (string?)null)
                .SetProperty(job => job.CompletedAtUtc, (DateTimeOffset?)null)
                .SetProperty(job => job.DiscardReason, (string?)null),
                cancellationToken);
    }

    private static IQueryable<LetterAnalysisJobRecord> LiveLeaseQuery(
        ChildrenDbContext context,
        LetterAnalysisWork work,
        DateTimeOffset nowUtc)
    {
        var rowVersion = work.RowVersion.ToArray();
        return context.LetterAnalysisJobs.Where(job =>
            job.DomainEventId == work.DomainEventId
            && job.State == "Leased"
            && job.LeaseId == work.LeaseId
            && job.LeaseUntilUtc > nowUtc
            && job.RowVersion == rowVersion);
    }

    private static bool IsClaimable(LetterAnalysisJobRecord job, DateTimeOffset nowUtc) =>
        job.State == "Pending"
        || (job.State == "RetryWaiting" && job.NextAttemptAtUtc <= nowUtc)
        || (job.State == "Leased" && job.LeaseUntilUtc <= nowUtc);

    private static bool OwnsLiveLease(
        LetterAnalysisJobRecord? job,
        LetterAnalysisWork work,
        DateTimeOffset nowUtc) =>
        job is not null
        && job.State == "Leased"
        && job.LeaseId == work.LeaseId
        && job.LeaseUntilUtc > nowUtc
        && job.RowVersion.AsSpan().SequenceEqual(work.RowVersion.Span);

    private static void ValidateCompletion(
        LetterAnalysisCompletion completion,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(completion.Work);
        ArgumentNullException.ThrowIfNull(completion.Wishes);
        ValidateUtc(completion.IntegrationEventOccurredAtUtc, nameof(completion.IntegrationEventOccurredAtUtc));
        if (completion.IntegrationEventOccurredAtUtc != nowUtc)
        {
            throw new ArgumentException("The integration event timestamp must equal its public registration time.", nameof(completion));
        }

        if (completion.PayloadUtf8.Length is 0 or > MaximumPayloadBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(completion), "The integration event payload must be 1 to 128 KiB.");
        }

        _ = StrictUtf8.GetString(completion.PayloadUtf8.Span);
        for (var index = 0; index < completion.Wishes.Count; index++)
        {
            var wish = completion.Wishes[index];
            if (wish.WishId == Guid.Empty
                || wish.LetterId != completion.Work.LetterId
                || wish.Ordinal != index + 1
                || string.IsNullOrWhiteSpace(wish.OriginalText))
            {
                throw new ArgumentException("The analyzed wishes are inconsistent with the claimed registration.", nameof(completion));
            }
        }
    }

    private async Task<LetterAnalysisCommitOutcome> ResolveOutcomeAsync(
        Guid domainEventId,
        Guid plannedIntegrationEventId,
        string expectedState,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var job = await context.LetterAnalysisJobs
            .AsNoTracking()
            .SingleOrDefaultAsync(record => record.DomainEventId == domainEventId, cancellationToken);
        if (job?.State != expectedState)
        {
            return LetterAnalysisCommitOutcome.Unknown;
        }

        if (expectedState == "Completed")
        {
            var integrationEvent = await context.IntegrationEvents
                .AsNoTracking()
                .SingleOrDefaultAsync(record => record.EventId == plannedIntegrationEventId, cancellationToken);
            return integrationEvent is not null
                && integrationEvent.LetterId == job.LetterId
                && integrationEvent.RequestId == (await context.DomainEvents
                    .AsNoTracking()
                    .Where(record => record.DomainEventId == domainEventId)
                    .Select(record => record.RequestId)
                    .SingleAsync(cancellationToken))
                ? LetterAnalysisCommitOutcome.Completed
                : LetterAnalysisCommitOutcome.Unknown;
        }

        return expectedState switch
        {
            "Discarded" => LetterAnalysisCommitOutcome.Discarded,
            "Blocked" => LetterAnalysisCommitOutcome.Blocked,
            "RetryWaiting" => LetterAnalysisCommitOutcome.RetryScheduled,
            _ => LetterAnalysisCommitOutcome.Unknown
        };
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        var sqlException = exception.InnerException as SqlException;
        return sqlException is { Number: 2601 or 2627 };
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("A UTC timestamp is required.", parameterName);
        }
    }
}
