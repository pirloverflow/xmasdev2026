using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

public sealed class LetterCaseStore(
    IDbContextFactory<SantaClausDbContext> contextFactory,
    TimeProvider timeProvider) : IIntakeStore
{
    private const string ChildrenSource = "urn:pirloverflow:saas:children";

    public async Task<IntakeReceiptResult> ReceiveAsync(
        ReceivedRegistration registration,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);

        var existingInbox = await context.Inbox.SingleOrDefaultAsync(
            item => item.Source == ChildrenSource && item.EventId == registration.EventId,
            cancellationToken);
        if (existingInbox is not null)
        {
            return existingInbox.PayloadHash == registration.PayloadHash
                ? IntakeReceiptResult.Duplicate
                : IntakeReceiptResult.Conflict;
        }

        var existingLetter = await context.Letters.SingleOrDefaultAsync(
            item => item.LetterId == registration.LetterId,
            cancellationToken);
        if (existingLetter is not null)
        {
            if (!string.Equals(existingLetter.RegistrationHash, registration.RegistrationHash, StringComparison.Ordinal))
            {
                return IntakeReceiptResult.Conflict;
            }

            context.Inbox.Add(CreateInbox(registration));
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return IntakeReceiptResult.Duplicate;
        }

        var now = timeProvider.GetUtcNow();
        context.Letters.Add(new SantaClausLetterRecord
        {
            LetterId = registration.LetterId,
            ChildReference = registration.ChildReference,
            ChildName = registration.ChildName,
            ChildEmail = registration.ChildEmail,
            OriginalText = registration.OriginalText,
            SubmittedAtUtc = registration.OccurredAtUtc,
            ReceivedAtUtc = now,
            Source = ChildrenSource,
            SourceEventId = registration.EventId,
            SourceRequestId = registration.RequestId,
            RegistrationHash = registration.RegistrationHash,
            RegistrationVersion = registration.RegistrationVersion,
            InputRevision = 1,
            AggregateVersion = 1,
            CaseVersion = 1,
            IntakeState = "Registered",
            EvaluationState = "Pending"
        });
        context.Wishes.AddRange(registration.Wishes.Select(wish => new SantaClausWishRecord
        {
            WishId = wish.WishId,
            LetterId = registration.LetterId,
            Ordinal = wish.Ordinal,
            OriginalText = wish.OriginalText,
            OriginalQuantityText = wish.OriginalQuantityText,
            ReviewState = "PendingEvaluation",
            DecisionState = "Pending"
        }));
        context.Inbox.Add(CreateInbox(registration));
        context.EvaluationJobs.Add(new SantaClausEvaluationJobRecord
        {
            JobId = Guid.NewGuid(),
            LetterId = registration.LetterId,
            InputRevision = 1,
            Status = "Pending"
        });
        context.History.Add(new SantaClausHistoryRecord
        {
            HistoryId = Guid.NewGuid(),
            LetterId = registration.LetterId,
            OccurrenceType = "LetterReceived",
            Authority = "ChildrenRegistration",
            Reason = $"Version {registration.RegistrationVersion} source registration received.",
            CausationId = registration.RequestId,
            SourceEventId = registration.EventId,
            CommittedCaseVersion = 1,
            OccurredAtUtc = now
        });
        var hintBody = JsonSerializer.SerializeToUtf8Bytes(new
        {
            letterId = registration.LetterId,
            caseVersion = 1
        });
        context.Outbox.Add(new SantaClausOutboxRecord
        {
            EventId = Guid.NewGuid(),
            LetterId = registration.LetterId,
            EventType = "LetterChanged",
            Destination = "UiHint",
            BodyUtf8 = hintBody,
            TraceParent = registration.TraceParent,
            TraceState = registration.TraceState,
            CreatedAtUtc = now,
            CommittedCaseVersion = 1,
            State = "Pending",
            NextAttemptAtUtc = now
        });

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return IntakeReceiptResult.Received;
    }

    public async Task RecordQuarantineAsync(
        QuarantineObservation observation,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await context.Quarantine.SingleOrDefaultAsync(
            item => item.QuarantineId == observation.QuarantineId,
            cancellationToken);
        if (existing is not null)
        {
            if (existing.PayloadHash != observation.PayloadHash
                || !existing.OriginalBytes.AsSpan().SequenceEqual(observation.OriginalBytes.Span)
                || existing.Namespace != observation.Namespace
                || existing.Entity != observation.Entity
                || existing.PartitionId != observation.PartitionId
                || existing.SequenceNumber != observation.SequenceNumber
                || existing.MetadataJson != observation.MetadataJson)
            {
                throw new InvalidOperationException("Quarantine observation identity was reused with different evidence.");
            }

            return;
        }

        context.Quarantine.Add(new SantaClausQuarantineRecord
        {
            QuarantineId = observation.QuarantineId,
            Namespace = observation.Namespace,
            Entity = observation.Entity,
            PartitionId = observation.PartitionId,
            SequenceNumber = observation.SequenceNumber,
            OriginalBytes = observation.OriginalBytes.ToArray(),
            MetadataJson = observation.MetadataJson,
            PayloadHash = observation.PayloadHash,
            SafeErrorCode = observation.SafeErrorCode,
            FirstSeenAtUtc = observation.FirstSeenAtUtc,
            Status = "Open",
            ResolutionHistoryJson = "[]"
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    private SantaClausInboxRecord CreateInbox(ReceivedRegistration registration) => new()
    {
        Source = ChildrenSource,
        EventId = registration.EventId,
        EventType = registration.EventType,
        PayloadHash = registration.PayloadHash,
        LetterId = registration.LetterId,
        Transport = registration.Transport,
        ReceivedAtUtc = registration.ReceivedAtUtc,
        AppliedAtUtc = timeProvider.GetUtcNow(),
        Namespace = registration.Namespace,
        Entity = registration.Entity,
        PartitionId = registration.PartitionId,
        SequenceNumber = registration.SequenceNumber
    };
}
