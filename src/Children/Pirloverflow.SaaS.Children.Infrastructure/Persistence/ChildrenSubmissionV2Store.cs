using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class ChildrenSubmissionV2Store(
    IDbContextFactory<ChildrenDbContext> contextFactory,
    TimeProvider timeProvider) : ISubmissionV2Store
{
    public async Task<StoredSubmissionV2?> FindByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var request = await context.SubmissionRequests.AsNoTracking()
            .SingleOrDefaultAsync(item => item.RequestId == requestId, cancellationToken);
        if (request?.RequestBodyHash is null)
        {
            return null;
        }

        var letter = await context.Letters.AsNoTracking()
            .SingleAsync(item => item.LetterId == request.LetterId, cancellationToken);
        var wishes = await context.RegisteredWishes.AsNoTracking()
            .Where(item => item.LetterId == request.LetterId)
            .OrderBy(item => item.Ordinal)
            .Select(item => new RegisteredWishReceiptV2(item.WishId, item.Ordinal))
            .ToArrayAsync(cancellationToken);
        var receipt = new SubmissionReceiptV2(
            request.RequestId,
            letter.LetterId,
            letter.ChildReference!.Value,
            letter.SubmittedAtUtc,
            wishes);
        return new StoredSubmissionV2(request.RequestBodyHash, receipt);
    }

    public async Task<SubmissionV2CommitOutcome> CommitAsync(
        SubmissionV2Commit submission,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        var existing = await context.SubmissionRequests.SingleOrDefaultAsync(
            item => item.RequestId == submission.Receipt.RequestId,
            cancellationToken);
        if (existing is not null)
        {
            var kind = string.Equals(existing.RequestBodyHash, submission.RequestBodyHash, StringComparison.Ordinal)
                ? SubmissionCommitOutcome.Replay
                : SubmissionCommitOutcome.Conflict;
            return new SubmissionV2CommitOutcome(
                kind,
                kind == SubmissionCommitOutcome.Replay
                    ? (await FindReceiptAsync(context, existing, cancellationToken))
                    : null);
        }

        var letter = submission.Letter;
        context.Letters.Add(new LetterRecord
        {
            LetterId = letter.LetterId,
            ChildName = letter.ChildName,
            ChildEmail = letter.ChildEmail,
            OriginalText = letter.OriginalText,
            SubmittedAtUtc = submission.OccurredAtUtc,
            AggregateVersion = 1,
            ChildReference = letter.ChildReference,
            SeasonYear = letter.SeasonYear,
            RegistrationVersion = 2
        });
        context.SubmissionRequests.Add(new SubmissionRequestRecord
        {
            RequestId = letter.RequestId,
            LetterId = letter.LetterId,
            RequestBodyHash = submission.RequestBodyHash,
            ContractVersion = 2
        });
        context.RegisteredWishes.AddRange(letter.Wishes.Select(wish => new RegisteredWishRecord
        {
            WishId = wish.WishId,
            LetterId = letter.LetterId,
            Ordinal = wish.Ordinal,
            OriginalText = wish.OriginalText,
            OriginalQuantityText = wish.OriginalQuantityText
        }));
        context.IntegrationEvents.Add(new IntegrationEventRecord
        {
            EventId = submission.EventId,
            LetterId = letter.LetterId,
            RequestId = letter.RequestId,
            EventType = "children.letter-submitted.v2",
            OccurredAtUtc = submission.OccurredAtUtc,
            PayloadJson = new System.Text.UTF8Encoding(false, true).GetString(submission.PayloadUtf8.Span),
            TraceParent = submission.TraceParent,
            TraceState = submission.TraceState
        });
        context.OutboxDeliveries.Add(new OutboxDeliveryRecord
        {
            EventId = submission.EventId,
            State = "Pending",
            AttemptCount = 0,
            AttemptNumber = 0,
            RetryCycle = 1,
            CycleAttemptCount = 0,
            NextAttemptAtUtc = timeProvider.GetUtcNow()
        });

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SubmissionV2CommitOutcome(SubmissionCommitOutcome.Registered, submission.Receipt);
    }

    private static async Task<SubmissionReceiptV2> FindReceiptAsync(
        ChildrenDbContext context,
        SubmissionRequestRecord request,
        CancellationToken cancellationToken)
    {
        var letter = await context.Letters.AsNoTracking()
            .SingleAsync(item => item.LetterId == request.LetterId, cancellationToken);
        var wishes = await context.RegisteredWishes.AsNoTracking()
            .Where(item => item.LetterId == request.LetterId)
            .OrderBy(item => item.Ordinal)
            .Select(item => new RegisteredWishReceiptV2(item.WishId, item.Ordinal))
            .ToArrayAsync(cancellationToken);
        return new SubmissionReceiptV2(
            request.RequestId,
            letter.LetterId,
            letter.ChildReference!.Value,
            letter.SubmittedAtUtc,
            wishes);
    }
}
