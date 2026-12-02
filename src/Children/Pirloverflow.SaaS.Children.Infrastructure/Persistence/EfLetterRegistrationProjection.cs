using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class EfLetterRegistrationProjection(
    IDbContextFactory<ChildrenDbContext> contextFactory,
    LetterDomainEventSerializer serializer,
    IOptions<ChildrenAnalysisOptions> analysisOptions) : ILetterRegistrationProjection
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public Task HandoffAsync(LetterRegistered registered, CancellationToken cancellationToken) =>
        ReconcileAsync(registered, createJob: true, cancellationToken);

    public Task RebuildProjectionAsync(LetterRegistered registered, CancellationToken cancellationToken) =>
        ReconcileAsync(registered, createJob: false, cancellationToken);

    private async Task ReconcileAsync(
        LetterRegistered registered,
        bool createJob,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registered);
        var serialized = serializer.Serialize(registered);
        var bodyHash = LetterRequestBodyHash.Compute(
            registered.ChildName,
            registered.ChildEmail,
            registered.OriginalText);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var letter = await context.Letters.SingleOrDefaultAsync(
            record => record.LetterId == Guid.Parse(registered.LetterId.Value),
            cancellationToken);
        var request = await context.SubmissionRequests.SingleOrDefaultAsync(
            record => record.RequestId == registered.RequestId,
            cancellationToken);
        var domainEvent = await context.DomainEvents.SingleOrDefaultAsync(
            record => record.DomainEventId == registered.MessageId,
            cancellationToken);
        var job = await context.LetterAnalysisJobs.SingleOrDefaultAsync(
            record => record.DomainEventId == registered.MessageId,
            cancellationToken);

        ValidateLetter(letter, registered);
        ValidateRequest(request, registered, bodyHash);
        ValidateDomainEvent(domainEvent, registered, serialized);
        if (job is not null)
        {
            if (letter is null || request is null || domainEvent is null)
            {
                throw new InvalidDataException("A registration job is missing one or more required projections.");
            }

            ValidateJob(job, registered);
            await transaction.RollbackAsync(cancellationToken);
            return;
        }

        if (letter is null)
        {
            context.Letters.Add(new LetterRecord
            {
                LetterId = Guid.Parse(registered.LetterId.Value),
                ChildName = registered.ChildName,
                ChildEmail = registered.ChildEmail,
                OriginalText = registered.OriginalText,
                SubmittedAtUtc = registered.SubmittedAtUtc,
                AggregateVersion = registered.StreamVersion,
                ChildReference = registered.ChildReference,
                SeasonYear = registered.SeasonYear,
                RegistrationVersion = registered.StreamVersion
            });
        }

        if (request is null)
        {
            context.SubmissionRequests.Add(new SubmissionRequestRecord
            {
                RequestId = registered.RequestId,
                LetterId = Guid.Parse(registered.LetterId.Value),
                RequestBodyHash = bodyHash,
                ContractVersion = 1
            });
        }

        if (domainEvent is null)
        {
            context.DomainEvents.Add(new LetterDomainEventRecord
            {
                DomainEventId = registered.MessageId,
                LetterId = Guid.Parse(registered.LetterId.Value),
                RequestId = registered.RequestId,
                StreamVersion = registered.StreamVersion,
                EventType = serialized.EventType,
                SchemaVersion = serialized.SchemaVersion,
                OccurredAtUtc = registered.SubmittedAtUtc,
                PayloadJson = StrictUtf8.GetString(serialized.PayloadUtf8.Span),
                TraceParent = ReadTrace(registered, "TraceParent"),
                TraceState = ReadTrace(registered, "TraceState")
            });
        }

        if (createJob)
        {
            var revision = analysisOptions.Value.Revision;
            if (string.IsNullOrWhiteSpace(revision) || revision.Length > 128)
            {
                throw new InvalidOperationException("Children analysis revision is not configured.");
            }

            context.LetterAnalysisJobs.Add(new LetterAnalysisJobRecord
            {
                DomainEventId = registered.MessageId,
                LetterId = Guid.Parse(registered.LetterId.Value),
                PlannedIntegrationEventId = Guid.NewGuid(),
                State = "Pending",
                AnalysisRevision = revision,
                AttemptCount = 0
            });
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            await VerifyWinningHandoffAsync(registered, cancellationToken);
        }
    }

    private async Task VerifyWinningHandoffAsync(
        LetterRegistered registered,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var letter = await context.Letters.AsNoTracking().SingleOrDefaultAsync(
            record => record.LetterId == Guid.Parse(registered.LetterId.Value),
            cancellationToken);
        var request = await context.SubmissionRequests.AsNoTracking().SingleOrDefaultAsync(
            record => record.RequestId == registered.RequestId,
            cancellationToken);
        var domainEvent = await context.DomainEvents.AsNoTracking().SingleOrDefaultAsync(
            record => record.DomainEventId == registered.MessageId,
            cancellationToken);
        var job = await context.LetterAnalysisJobs.AsNoTracking().SingleOrDefaultAsync(
            record => record.DomainEventId == registered.MessageId,
            cancellationToken);
        ValidateLetter(letter, registered);
        ValidateRequest(request, registered, LetterRequestBodyHash.Compute(
            registered.ChildName,
            registered.ChildEmail,
            registered.OriginalText));
        ValidateDomainEvent(domainEvent, registered, serializer.Serialize(registered));
        if (letter is null || request is null || domainEvent is null || job is null)
        {
            throw new InvalidDataException("The winning registration handoff is incomplete.");
        }

        ValidateJob(job, registered);
    }

    private static void ValidateLetter(LetterRecord? record, LetterRegistered registered)
    {
        if (record is not null
            && (record.ChildName != registered.ChildName
                || record.ChildEmail != registered.ChildEmail
                || record.OriginalText != registered.OriginalText
                || record.SubmittedAtUtc != registered.SubmittedAtUtc
                || record.AggregateVersion != registered.StreamVersion
                || record.ChildReference != registered.ChildReference
                || record.SeasonYear != registered.SeasonYear
                || record.RegistrationVersion != registered.StreamVersion))
        {
            throw new InvalidDataException("The existing letter projection differs from its authoritative event.");
        }
    }

    private static void ValidateRequest(
        SubmissionRequestRecord? record,
        LetterRegistered registered,
        string bodyHash)
    {
        if (record is not null
            && (record.LetterId != Guid.Parse(registered.LetterId.Value)
                || record.ContractVersion != 1
                || record.RequestBodyHash is not null
                && !string.Equals(record.RequestBodyHash, bodyHash, StringComparison.Ordinal)))
        {
            throw new InvalidDataException("The existing submission projection differs from its authoritative event.");
        }
    }

    private static void ValidateDomainEvent(
        LetterDomainEventRecord? record,
        LetterRegistered registered,
        SerializedLetterDomainEvent serialized)
    {
        if (record is not null
            && (record.LetterId != Guid.Parse(registered.LetterId.Value)
                || record.RequestId != registered.RequestId
                || record.StreamVersion != registered.StreamVersion
                || record.EventType != serialized.EventType
                || record.SchemaVersion != serialized.SchemaVersion
                || record.OccurredAtUtc != registered.SubmittedAtUtc
                || record.PayloadJson != StrictUtf8.GetString(serialized.PayloadUtf8.Span)
                || record.TraceParent != ReadTrace(registered, "TraceParent")
                || record.TraceState != ReadTrace(registered, "TraceState")))
        {
            throw new InvalidDataException("The existing domain-event projection differs from its authoritative event.");
        }
    }

    private static void ValidateJob(LetterAnalysisJobRecord record, LetterRegistered registered)
    {
        if (record.LetterId != Guid.Parse(registered.LetterId.Value)
            || record.DomainEventId != registered.MessageId
            || record.PlannedIntegrationEventId == Guid.Empty)
        {
            throw new InvalidDataException("The existing analysis receipt differs from its authoritative event.");
        }
    }

    private static string? ReadTrace(LetterRegistered registered, string key) =>
        registered.Headers.Customs.TryGetValue(key, out var value) ? value : null;

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
