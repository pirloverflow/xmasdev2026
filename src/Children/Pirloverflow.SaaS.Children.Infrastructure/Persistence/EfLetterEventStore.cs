using System.Data.Common;
using System.Diagnostics;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Diagnostics;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class EfLetterEventStore(
    IDbContextFactory<ChildrenDbContext> contextFactory,
    ChildrenCesReadiness cesReadiness,
    LetterDomainEventSerializer serializer) : ILetterEventStore
{
    private const int MaximumEventPayloadBytes = 128 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public async Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await (
            from request in context.SubmissionRequests.AsNoTracking()
            join letter in context.Letters.AsNoTracking() on request.LetterId equals letter.LetterId
            where request.RequestId == requestId
            select new LetterRegistrationReceipt(
                request.RequestId,
                letter.LetterId,
                letter.SubmittedAtUtc,
                request.RequestBodyHash,
                letter.ChildName,
                letter.ChildEmail,
                letter.OriginalText))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StoredLetterDomainEvent>> ReadStreamAsync(
        Guid letterId,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.DomainEvents
            .AsNoTracking()
            .Where(record => record.LetterId == letterId)
            .OrderBy(record => record.StreamVersion)
            .Select(record => new StoredLetterDomainEvent(
                record.DomainEventId,
                record.LetterId,
                record.RequestId,
                record.StreamVersion,
                record.EventType,
                record.SchemaVersion,
                record.OccurredAtUtc,
                record.PayloadJson,
                record.TraceParent,
                record.TraceState))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<LetterRegistrationCommitOutcome> CommitRegistrationAsync(
        LetterRegistrationCommit registration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registration);
        ValidateTraceContext(registration.TraceParent, registration.TraceState);
        var domainEvent = new LetterRegistered(
            registration.RequestId,
            registration.ChildReference,
            new LetterId(registration.LetterId.ToString("D")),
            registration.SeasonYear,
            registration.ChildName,
            registration.ChildEmail,
            registration.OriginalText,
            registration.SubmittedAtUtc,
            1);
        var serialized = serializer.Serialize(domainEvent);
        if (serialized.PayloadUtf8.Length > MaximumEventPayloadBytes)
        {
            return LetterRegistrationCommitOutcome.TooLarge;
        }

        var persistResult = await PersistRegistrationAsync(registration, serialized, cancellationToken);
        if (persistResult is PersistResult.Committed)
        {
            return LetterRegistrationCommitOutcome.Registered;
        }

        if (persistResult is PersistResult.NotReady)
        {
            return LetterRegistrationCommitOutcome.RolledBack;
        }

        if (persistResult is PersistResult.RolledBack)
        {
            return LetterRegistrationCommitOutcome.RolledBack;
        }

        var winner = await FindByRequestIdAsync(registration.RequestId, cancellationToken);
        if (winner is not null)
        {
            return string.Equals(
                winner.RequestBodyHash,
                registration.RequestBodyHash,
                StringComparison.Ordinal)
                ? LetterRegistrationCommitOutcome.Replay
                : LetterRegistrationCommitOutcome.Conflict;
        }

        return LetterRegistrationCommitOutcome.Unknown;
    }

    private async Task<PersistResult> PersistRegistrationAsync(
        LetterRegistrationCommit registration,
        SerializedLetterDomainEvent serialized,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        if (!await cesReadiness.IsReadyAsync(context, cancellationToken))
        {
            return PersistResult.NotReady;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var letterRegistered = new LetterDomainEventRecord
        {
            DomainEventId = registration.DomainEventId,
            LetterId = registration.LetterId,
            RequestId = registration.RequestId,
            StreamVersion = 1,
            EventType = serialized.EventType,
            SchemaVersion = serialized.SchemaVersion,
            OccurredAtUtc = registration.SubmittedAtUtc,
            PayloadJson = StrictUtf8.GetString(serialized.PayloadUtf8.Span),
            TraceParent = registration.TraceParent,
            TraceState = registration.TraceState
        };
        context.Letters.Add(new LetterRecord
        {
            LetterId = registration.LetterId,
            ChildName = registration.ChildName,
            ChildEmail = registration.ChildEmail,
            OriginalText = registration.OriginalText,
            SubmittedAtUtc = registration.SubmittedAtUtc,
            AggregateVersion = 1,
            ChildReference = registration.ChildReference,
            SeasonYear = registration.SeasonYear,
            RegistrationVersion = 1
        });
        context.SubmissionRequests.Add(new SubmissionRequestRecord
        {
            RequestId = registration.RequestId,
            LetterId = registration.LetterId,
            RequestBodyHash = registration.RequestBodyHash,
            ContractVersion = 1
        });
        context.DomainEvents.Add(letterRegistered);
        context.LetterAnalysisJobs.Add(new LetterAnalysisJobRecord
        {
            DomainEventId = registration.DomainEventId,
            LetterId = registration.LetterId,
            PlannedIntegrationEventId = registration.PlannedIntegrationEventId,
            State = "Pending",
            AnalysisRevision = registration.AnalysisRevision,
            AttemptCount = 0
        });

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsRequestIdUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            return PersistResult.RequestExists;
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return PersistResult.RolledBack;
        }

        try
        {
            await transaction.CommitAsync(cancellationToken);
            return PersistResult.Committed;
        }
        catch (DbException)
        {
            return PersistResult.CommitUnknown;
        }
    }

    private static bool IsRequestIdUniqueViolation(DbUpdateException exception)
    {
        var sqlException = exception.InnerException as SqlException;
        return sqlException is { Number: 2601 or 2627 }
            && (sqlException.Message.Contains("ChildrenSubmissionRequests", StringComparison.OrdinalIgnoreCase)
                || sqlException.Message.Contains("ChildrenDomainEvents", StringComparison.OrdinalIgnoreCase));
    }

    private static void ValidateTraceContext(string? traceParent, string? traceState)
    {
        if (traceParent is null && traceState is null)
        {
            return;
        }

        if (traceParent is null
            || !ActivityContext.TryParse(traceParent, traceState, isRemote: true, out _))
        {
            throw new ArgumentException("The trace context is not a valid W3C trace context.");
        }
    }

    private enum PersistResult
    {
        Committed,
        NotReady,
        RolledBack,
        RequestExists,
        CommitUnknown
    }
}
