using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class EfSubmissionStore(IDbContextFactory<ChildrenDbContext> contextFactory) : ISubmissionStore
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
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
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
                PayloadUtf8 = submission.PayloadUtf8.ToArray(),
                TraceParent = submission.TraceParent,
                TraceState = submission.TraceState
            });
            context.OutboxDeliveries.Add(new OutboxDeliveryRecord
            {
                EventId = submission.EventId,
                State = "Pending",
                AttemptCount = 0,
                NextAttemptAtUtc = submission.SubmittedAtUtc
            });
            await context.SaveChangesAsync(cancellationToken);
            return SubmissionCommitOutcome.Registered;
        }
        catch (DbUpdateException exception) when (IsRequestIdUniqueViolation(exception))
        {
            var winner = await FindByRequestIdAsync(submission.RequestId, cancellationToken);
            if (winner is null)
            {
                throw;
            }

            return Matches(winner, submission)
                ? SubmissionCommitOutcome.Replay
                : SubmissionCommitOutcome.Conflict;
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
