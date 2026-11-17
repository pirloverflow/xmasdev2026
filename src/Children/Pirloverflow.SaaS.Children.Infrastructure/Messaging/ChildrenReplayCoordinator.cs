using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class ChildrenReplayCoordinator(
    IDbContextFactory<ChildrenDbContext> contextFactory,
    IEventHubsCapacityProbe capacityProbe,
    IConfiguration configuration,
    IOptions<ChildrenOptions> options,
    TimeProvider timeProvider,
    ILogger<ChildrenReplayCoordinator> logger) : BackgroundService
{
    private const int PageSize = 32;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var currentOptions = options.Value;
                var targetNamespace = ChildrenReplayIntent.RuntimeNamespace(
                    currentOptions,
                    configuration.GetConnectionString("children-letters"));
                var hubName = currentOptions.EventHubName.Trim().ToLowerInvariant();
                await CreateConfiguredIntentAsync(
                    currentOptions,
                    targetNamespace,
                    hubName,
                    stoppingToken);
                await ResumeActiveIntentsAsync(targetNamespace, hubName, stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogCritical(exception, "Children replay coordinator stopped after an unexpected failure.");
                throw;
            }
        }
    }

    private async Task CreateConfiguredIntentAsync(
        ChildrenOptions currentOptions,
        string targetNamespace,
        string hubName,
        CancellationToken cancellationToken)
    {
        if (currentOptions.ReplayRequestId is null
            && currentOptions.ReplayFromUtc is null
            && currentOptions.ReplayReason is null)
        {
            return;
        }

        var intent = ChildrenReplayIntent.FromOptions(currentOptions, targetNamespace, hubName);
        var outcome = await CreateOrMatchAsync(intent, cancellationToken);
        if (outcome != "Accepted")
        {
            logger.LogWarning("Children replay request {RequestId} was not admitted: {Outcome}.", intent.RequestId, outcome);
        }
    }

    private async Task<string> CreateOrMatchAsync(
        ChildrenReplayIntent intent,
        CancellationToken cancellationToken)
    {
        try
        {
            return await CreateOrMatchCoreAsync(intent, cancellationToken);
        }
        catch (DbUpdateException)
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            var existing = await context.ReplayRequests.AsNoTracking()
                .SingleOrDefaultAsync(request => request.RequestId == intent.RequestId, cancellationToken);
            if (existing is not null)
            {
                return intent.MatchOutcome(existing);
            }

            var activeTarget = await context.ReplayRequests.AsNoTracking().AnyAsync(
                request => request.ProducerNamespace == intent.ProducerNamespace
                    && request.EventHubName == intent.EventHubName
                    && (request.State == "Pending" || request.State == "Running"),
                cancellationToken);
            if (activeTarget)
            {
                return "children_replay_in_progress";
            }

            throw;
        }
    }

    private async Task<string> CreateOrMatchCoreAsync(
        ChildrenReplayIntent intent,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var existing = await context.ReplayRequests
            .Include(request => request.Items)
            .SingleOrDefaultAsync(request => request.RequestId == intent.RequestId, cancellationToken);
        if (existing is not null)
        {
            return intent.MatchOutcome(existing);
        }

        var activeTarget = await context.ReplayRequests.AnyAsync(
            request => request.ProducerNamespace == intent.ProducerNamespace
                && request.EventHubName == intent.EventHubName
                && (request.State == "Pending" || request.State == "Running"),
            cancellationToken);
        if (activeTarget)
        {
            return "children_replay_in_progress";
        }

        var eventIds = await context.IntegrationEvents
            .Where(integrationEvent => integrationEvent.EventType == "children.letter-submitted.v2"
                && integrationEvent.OccurredAtUtc >= intent.FromUtc)
            .OrderBy(integrationEvent => integrationEvent.OccurredAtUtc)
            .ThenBy(integrationEvent => integrationEvent.EventId)
            .Select(integrationEvent => integrationEvent.EventId)
            .ToArrayAsync(cancellationToken);
        var request = new ChildrenReplayRequestRecord
        {
            RequestId = intent.RequestId,
            RequestHash = intent.RequestHash,
            ProducerNamespace = intent.ProducerNamespace,
            EventHubName = intent.EventHubName,
            FromUtc = intent.FromUtc,
            Reason = intent.Reason,
            CapturedAtUtc = timeProvider.GetUtcNow(),
            State = eventIds.Length == 0 ? "Completed" : "Pending",
            Items = eventIds.Select(eventId => new ChildrenReplayItemRecord
            {
                RequestId = intent.RequestId,
                EventId = eventId,
                State = "Pending"
            }).ToArray()
        };
        context.ReplayRequests.Add(request);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return "Accepted";
    }

    private async Task ResumeActiveIntentsAsync(
        string runtimeNamespace,
        string hubName,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var requestIds = await context.ReplayRequests.AsNoTracking()
            .Where(request => (request.State == "Pending" || request.State == "Running")
                && request.ProducerNamespace == runtimeNamespace
                && request.EventHubName == hubName)
            .OrderBy(request => request.CapturedAtUtc)
            .Select(request => request.RequestId)
            .Take(PageSize)
            .ToArrayAsync(cancellationToken);

        var mismatched = await context.ReplayRequests.AsNoTracking()
            .Where(request => (request.State == "Pending" || request.State == "Running")
                && (request.ProducerNamespace != runtimeNamespace
                    || request.EventHubName != hubName))
            .OrderBy(request => request.CapturedAtUtc)
            .Select(request => request.RequestId)
            .FirstOrDefaultAsync(cancellationToken);
        if (mismatched != Guid.Empty)
        {
            logger.LogError(
                "Children replay request {RequestId} target differs from runtime configuration: children_replay_target_mismatch.",
                mismatched);
        }

        foreach (var requestId in requestIds)
        {
            await ProcessPendingBatchAsync(requestId, cancellationToken);
        }
    }

    private async Task ProcessPendingBatchAsync(Guid requestId, CancellationToken cancellationToken)
    {
        await using var readContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var eventIds = await readContext.ReplayItems.AsNoTracking()
            .Where(candidate => candidate.RequestId == requestId
                && candidate.State == "Pending"
                && candidate.AssignedRetryCycle == null)
            .OrderBy(candidate => candidate.EventId)
            .Select(candidate => candidate.EventId)
            .Take(PageSize)
            .ToArrayAsync(cancellationToken);
        if (eventIds.Length == 0)
        {
            await ReconcileRequestAsync(requestId, cancellationToken);
            return;
        }

        foreach (var eventId in eventIds)
        {
            await ProcessItemAsync(requestId, eventId, cancellationToken);
        }
    }

    private async Task ProcessItemAsync(
        Guid requestId,
        Guid eventId,
        CancellationToken cancellationToken)
    {
        await using var readContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var item = await readContext.ReplayItems.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.RequestId == requestId
                && candidate.EventId == eventId
                && candidate.State == "Pending"
                && candidate.AssignedRetryCycle == null, cancellationToken);
        if (item is null)
        {
            return;
        }

        var integrationEvent = await readContext.IntegrationEvents.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.EventId == item.EventId, cancellationToken);
        var delivery = await readContext.OutboxDeliveries.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.EventId == item.EventId, cancellationToken);
        if (integrationEvent is null || delivery is null
            || integrationEvent.EventType != "children.letter-submitted.v2"
            || !ChildrenEventPayloadValidator.IsValid(integrationEvent))
        {
            await SettleIneligibleAsync(requestId, item.EventId, "children_replay_invalid_work", cancellationToken);
            return;
        }

        var now = timeProvider.GetUtcNow();
        if (delivery.State == "Leased" && delivery.LeaseUntilUtc > now)
        {
            return;
        }

        if (delivery.State == "Leased")
        {
            await RecoverExpiredLeaseAsync(requestId, item, delivery, now, cancellationToken);
            return;
        }

        if (delivery.FailureClass == "InvalidWork")
        {
            await SettleIneligibleAsync(requestId, item.EventId, "children_replay_invalid_work", cancellationToken);
            return;
        }

        if (delivery.FailureClass is "Configuration" or "Unexpected"
            && delivery.LastErrorCode != "event_hub_capacity_exceeded"
            && delivery.FailureConfigurationRevision == options.Value.Outbox.Retry.ConfigurationRevision)
        {
            await SettleIneligibleAsync(requestId, item.EventId, "children_replay_remediation_required", cancellationToken);
            return;
        }

        var capacity = await capacityProbe.CheckAsync(
            integrationEvent.PayloadUtf8,
            integrationEvent.LetterId.ToString("D"),
            cancellationToken);
        if (capacity != CapacityProbeResult.Fits)
        {
            var code = capacity == CapacityProbeResult.TooLarge
                ? "event_hub_capacity_exceeded"
                : "event_hub_capacity_unavailable";
            await SettleIneligibleAsync(requestId, item.EventId, code, cancellationToken);
            return;
        }

        await AssignCycleAsync(requestId, item, delivery, cancellationToken);
    }

    private async Task AssignCycleAsync(
        Guid requestId,
        ChildrenReplayItemRecord observedItem,
        OutboxDeliveryRecord observedDelivery,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var item = await context.ReplayItems.SingleAsync(
            candidate => candidate.RequestId == requestId && candidate.EventId == observedItem.EventId,
            cancellationToken);
        var delivery = await context.OutboxDeliveries.SingleAsync(
            candidate => candidate.EventId == observedItem.EventId,
            cancellationToken);
        if (item.State != "Pending"
            || item.AssignedRetryCycle.HasValue
            || !item.RowVersion.SequenceEqual(observedItem.RowVersion)
            || !delivery.RowVersion.SequenceEqual(observedDelivery.RowVersion)
            || (delivery.State == "Leased" && delivery.LeaseUntilUtc > timeProvider.GetUtcNow()))
        {
            return;
        }

        if (delivery.State == "Leased")
        {
            await RecoverLeaseInTransactionAsync(
                context,
                delivery,
                timeProvider.GetUtcNow(),
                options.Value.Outbox.Retry);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        if (delivery.FailureClass == "InvalidWork")
        {
            item.State = "NeedsAttention";
            item.LastSafeErrorCode = "children_replay_invalid_work";
            var blockedRequest = await context.ReplayRequests.SingleAsync(
                request => request.RequestId == requestId,
                cancellationToken);
            await ChildrenReplayState.ReconcileAsync(context, blockedRequest, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var request = await context.ReplayRequests.SingleAsync(
            candidate => candidate.RequestId == requestId,
            cancellationToken);
        if (request.State is "Completed" or "NeedsAttention")
        {
            return;
        }

        if (!ChildrenReplayCycleAssignment.TryAssign(item, delivery, timeProvider.GetUtcNow()))
        {
            return;
        }

        request.State = "Running";
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task RecoverExpiredLeaseAsync(
        Guid requestId,
        ChildrenReplayItemRecord observedItem,
        OutboxDeliveryRecord observedDelivery,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var item = await context.ReplayItems.SingleAsync(
            candidate => candidate.RequestId == requestId && candidate.EventId == observedItem.EventId,
            cancellationToken);
        var delivery = await context.OutboxDeliveries.SingleAsync(
            candidate => candidate.EventId == observedItem.EventId,
            cancellationToken);
        if (!item.RowVersion.SequenceEqual(observedItem.RowVersion)
            || !delivery.RowVersion.SequenceEqual(observedDelivery.RowVersion)
            || delivery.State != "Leased"
            || delivery.LeaseUntilUtc > now)
        {
            return;
        }

        await RecoverLeaseInTransactionAsync(
            context,
            delivery,
            now,
            options.Value.Outbox.Retry);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task SettleIneligibleAsync(
        Guid requestId,
        Guid eventId,
        string safeCode,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var item = await context.ReplayItems.SingleOrDefaultAsync(
            candidate => candidate.RequestId == requestId
                && candidate.EventId == eventId
                && candidate.State == "Pending"
                && candidate.AssignedRetryCycle == null,
            cancellationToken);
        if (item is null)
        {
            return;
        }

        item.State = "NeedsAttention";
        item.LastSafeErrorCode = safeCode;
        var request = await context.ReplayRequests.SingleAsync(
            candidate => candidate.RequestId == requestId,
            cancellationToken);
        await ChildrenReplayState.ReconcileAsync(context, request, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task ReconcileRequestAsync(Guid requestId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var request = await context.ReplayRequests.SingleAsync(
            candidate => candidate.RequestId == requestId,
            cancellationToken);
        var previousState = request.State;
        await ChildrenReplayState.ReconcileAsync(context, request, cancellationToken);
        if (request.State != previousState)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    internal static Task RecoverLeaseInTransactionAsync(
        ChildrenDbContext context,
        OutboxDeliveryRecord delivery,
        DateTimeOffset now,
        ChildrenOptions.RetryOptions retry)
    {
        if (delivery.ActiveAttemptId is { } attemptId
            && delivery.ActiveAttemptStartedAtUtc is { } startedAt)
        {
            context.OutboxAttempts.Add(new ChildrenOutboxAttemptRecord
            {
                AttemptId = attemptId,
                EventId = delivery.EventId,
                AttemptNumber = delivery.AttemptNumber,
                RetryCycle = delivery.RetryCycle,
                StartedAtUtc = startedAt,
                EndedAtUtc = now,
                Outcome = "Interrupted",
                FailureClass = "Transient",
                SafeFailureCode = "outbox_lease_expired"
            });
        }

        delivery.State = "Pending";
        delivery.LeaseId = null;
        delivery.LeaseUntilUtc = null;
        delivery.ActiveAttemptId = null;
        delivery.ActiveAttemptStartedAtUtc = null;
        delivery.NextAttemptAtUtc = now;
        if (delivery.CycleDeadlineUtc is { } deadline
            && ChildrenOutboxPolicy.IsExhausted(
                delivery.CycleAttemptCount,
                now,
                deadline,
                now,
                retry))
        {
            delivery.State = "NeedsAttention";
            delivery.NextAttemptAtUtc = null;
            delivery.FailureClass = "Transient";
            delivery.LastErrorCode = "outbox_retry_budget_exhausted";
            delivery.FailureConfigurationRevision = retry.ConfigurationRevision;
        }

        return Task.CompletedTask;
    }
}
