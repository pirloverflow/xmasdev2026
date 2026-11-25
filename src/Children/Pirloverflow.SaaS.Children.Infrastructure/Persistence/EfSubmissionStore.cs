using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Diagnostics;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class EfSubmissionStore(
    IDbContextFactory<ChildrenDbContext> contextFactory,
    ChildrenCesReadiness cesReadiness) : ISubmissionStore
{
    public async Task<StoredSubmission?> FindByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await (
            from request in context.SubmissionRequests.AsNoTracking()
            join letter in context.Letters.AsNoTracking() on request.LetterId equals letter.LetterId
            where request.RequestId == requestId
            select new StoredSubmission(
                request.RequestId,
                new LetterId(letter.LetterId.ToString()),
                letter.ChildName,
                letter.ChildEmail,
                letter.OriginalText,
                letter.SubmittedAtUtc))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<SubmissionCommitOutcome> CommitAsync(
        SubmissionCommit submission,
        CancellationToken cancellationToken)
    {
        using var activity = DeliveryDiagnostics.StartCommit(
            submission.RequestId,
            Guid.Parse(submission.LetterId.Value),
            submission.EventId);
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            bool isCesReady;
            using (var readinessActivity = DeliveryDiagnostics.StartCesReadinessCheck())
            {
                isCesReady = await cesReadiness.IsReadyAsync(context, cancellationToken);
                DeliveryDiagnostics.RecordCesReadiness(readinessActivity, isCesReady);
            }

            if (!isCesReady)
            {
                DeliveryDiagnostics.RecordCommitOutcome(activity, "not_ready");
                return SubmissionCommitOutcome.RolledBack;
            }

            context.Letters.Add(new LetterRecord
            {
                LetterId = Guid.Parse(submission.LetterId.Value),
                ChildName = submission.ChildName,
                ChildEmail = submission.ChildEmail,
                OriginalText = submission.OriginalText,
                SubmittedAtUtc = submission.SubmittedAtUtc,
                AggregateVersion = submission.AggregateVersion
            });
            context.SubmissionRequests.Add(new SubmissionRequestRecord
            {
                RequestId = submission.RequestId,
                LetterId = Guid.Parse(submission.LetterId.Value)
            });
            context.IntegrationEvents.Add(new IntegrationEventRecord
            {
                EventId = submission.EventId,
                LetterId = Guid.Parse(submission.LetterId.Value),
                RequestId = submission.RequestId,
                EventType = "children.letter-submitted.v1",
                OccurredAtUtc = submission.SubmittedAtUtc,
                PayloadJson = new UTF8Encoding(false, true).GetString(submission.PayloadUtf8.Span),
                TraceParent = submission.TraceParent,
                TraceState = submission.TraceState
            });
            await context.SaveChangesAsync(cancellationToken);
            DeliveryDiagnostics.RecordCommitOutcome(activity, "committed");
            return SubmissionCommitOutcome.Registered;
        }
        catch (DbUpdateException exception) when (IsRequestIdUniqueViolation(exception))
        {
            var winner = await FindByRequestIdAsync(submission.RequestId, cancellationToken);
            if (winner is null)
            {
                DeliveryDiagnostics.RecordCommitOutcome(activity, "unique_violation_unverified");
                throw;
            }

            var outcome = Matches(winner, submission)
                ? SubmissionCommitOutcome.Replay
                : SubmissionCommitOutcome.Conflict;
            DeliveryDiagnostics.RecordCommitOutcome(activity, outcome.ToString());
            return outcome;
        }
        catch
        {
            DeliveryDiagnostics.RecordCommitOutcome(activity, "failed");
            throw;
        }
    }

    private static bool IsRequestIdUniqueViolation(DbUpdateException exception)
    {
        var sqlException = exception.InnerException as SqlException;
        return sqlException is { Number: 2601 or 2627 }
            && sqlException.Message.Contains("ChildrenSubmissionRequests", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Matches(StoredSubmission existing, SubmissionCommit submission) =>
        string.Equals(existing.ChildName, submission.ChildName, StringComparison.Ordinal)
        && string.Equals(existing.ChildEmail, submission.ChildEmail, StringComparison.Ordinal)
        && string.Equals(existing.OriginalText, submission.OriginalText, StringComparison.Ordinal);
}
