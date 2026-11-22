using System.Data;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using Azure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class ChildrenEventHubsDispatcher : BackgroundService, IAsyncDisposable
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MinimumLease = TimeSpan.FromSeconds(120);

    private readonly IDbContextFactory<ChildrenDbContext> _contextFactory;
    private readonly IEventHubsCapacityProbe _capacityProbe;
    private readonly ChildrenOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ChildrenEventHubsDispatcher> _logger;
    private readonly string _producerNamespace;
    private readonly EventHubProducerClient _producer;

    public ChildrenEventHubsDispatcher(
        IDbContextFactory<ChildrenDbContext> contextFactory,
        IEventHubsCapacityProbe capacityProbe,
        IConfiguration configuration,
        IOptions<ChildrenOptions> options,
        TimeProvider timeProvider,
        ILogger<ChildrenEventHubsDispatcher> logger)
    {
        _contextFactory = contextFactory;
        _capacityProbe = capacityProbe;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;

        var connectionString = configuration.GetConnectionString("children-letters");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The Event Hubs producer connection is required.");
        }

        _producerNamespace = ChildrenReplayIntent.RuntimeNamespace(_options, connectionString);
        _producer = new EventHubProducerClient(
            connectionString,
            _options.EventHubName,
            new EventHubProducerClientOptions
            {
                RetryOptions = new EventHubsRetryOptions
                {
                    Mode = EventHubsRetryMode.Fixed,
                    MaximumRetries = 0
                }
            });
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await DispatchOneAsync(stoppingToken))
                {
                    await Task.Delay(IdleDelay, _timeProvider, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogCritical(exception, "Children Event Hubs dispatcher stopped after an unexpected failure.");
                throw;
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await _producer.CloseAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _producer.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private async Task<bool> DispatchOneAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var runtimeEventHubName = _options.EventHubName.Trim().ToLowerInvariant();
        await using var readContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var candidate = await (
            from delivery in readContext.OutboxDeliveries.AsNoTracking()
            join integrationEvent in readContext.IntegrationEvents.AsNoTracking()
                on delivery.EventId equals integrationEvent.EventId
            where (delivery.State == "Pending"
                    && delivery.NextAttemptAtUtc != null
                    && delivery.NextAttemptAtUtc <= now)
                || (delivery.State == "Leased" && delivery.LeaseUntilUtc <= now)
            where !readContext.ReplayItems.AsNoTracking().Any(item =>
                item.EventId == delivery.EventId
                && item.AssignedRetryCycle == delivery.RetryCycle
                && item.State == "Queued"
                && readContext.ReplayRequests.AsNoTracking().Any(request =>
                    request.RequestId == item.RequestId
                    && (request.ProducerNamespace != _producerNamespace
                        || request.EventHubName != runtimeEventHubName)))
            orderby delivery.NextAttemptAtUtc, integrationEvent.OccurredAtUtc, delivery.EventId
            select new DispatchCandidate(
                integrationEvent.EventId,
                integrationEvent.LetterId,
                integrationEvent.EventType,
                integrationEvent.OccurredAtUtc,
                integrationEvent.PayloadUtf8,
                delivery.State,
                delivery.RetryCycle,
                delivery.NextAttemptAtUtc,
                delivery.LeaseUntilUtc,
                delivery.RowVersion))
            .FirstOrDefaultAsync(cancellationToken);
        if (candidate is null)
        {
            return false;
        }

        if (candidate.State == "Leased")
        {
            await RecoverExpiredLeaseAsync(candidate, now, cancellationToken);
            return true;
        }

        var replayTarget = await (
            from item in readContext.ReplayItems.AsNoTracking()
            join request in readContext.ReplayRequests.AsNoTracking()
                on item.RequestId equals request.RequestId
            where item.EventId == candidate.EventId
                && item.AssignedRetryCycle == candidate.RetryCycle
                && item.State == "Queued"
            select new { request.ProducerNamespace, request.EventHubName })
            .FirstOrDefaultAsync(cancellationToken);
        if (replayTarget is not null
            && (replayTarget.ProducerNamespace != _producerNamespace
                || replayTarget.EventHubName != runtimeEventHubName))
        {
            _logger.LogError(
                "Children replay dispatch for {EventId} was blocked: children_replay_target_mismatch.",
                candidate.EventId);
            return false;
        }

        var integrationEventRecord = new IntegrationEventRecord
        {
            EventId = candidate.EventId,
            LetterId = candidate.LetterId,
            RequestId = Guid.Empty,
            EventType = candidate.EventType,
            OccurredAtUtc = candidate.OccurredAtUtc,
            PayloadJson = new System.Text.UTF8Encoding(false, true).GetString(candidate.PayloadUtf8)
        };
        if (!ChildrenEventPayloadValidator.IsValid(integrationEventRecord))
        {
            await MarkPreflightFailureAsync(
                candidate,
                "InvalidWork",
                "children_outbox_invalid_event",
                cancellationToken);
            return true;
        }

        var partitionKey = candidate.LetterId.ToString("D");
        var capacity = await _capacityProbe.CheckAsync(candidate.PayloadUtf8, partitionKey, cancellationToken);
        if (capacity != CapacityProbeResult.Fits)
        {
            await MarkPreflightFailureAsync(
                candidate,
                "Configuration",
                capacity == CapacityProbeResult.TooLarge
                    ? "event_hub_capacity_exceeded"
                    : "event_hub_capacity_unavailable",
                cancellationToken);
            return true;
        }

        var claim = await TryClaimAsync(candidate, cancellationToken);
        if (claim is null)
        {
            return true;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(claim.AttemptTimeout);
        try
        {
            await _producer.SendAsync(
                [new EventData(candidate.PayloadUtf8)],
                new SendEventOptions { PartitionKey = partitionKey },
                timeout.Token);
            await CompleteAttemptAsync(claim, "Sent", null, null, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var failureClass = Classify(exception);
            var errorCode = SafeCode(exception, failureClass);
            await CompleteAttemptAsync(claim, "Failed", failureClass, errorCode, cancellationToken);
            if (failureClass == "Unexpected")
            {
                throw new InvalidOperationException(
                    $"Unexpected Children Event Hubs dispatch failure for event {claim.EventId:D}.",
                    exception);
            }

            _logger.LogWarning(
                "Children outbox event {EventId} failed with {FailureClass}/{ErrorCode}.",
                claim.EventId,
                failureClass,
                errorCode);
        }

        return true;
    }

    private async Task<DispatchClaim?> TryClaimAsync(
        DispatchCandidate candidate,
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var delivery = await context.OutboxDeliveries.SingleOrDefaultAsync(
            record => record.EventId == candidate.EventId,
            cancellationToken);
        var now = _timeProvider.GetUtcNow();
        if (delivery is null
            || delivery.State != "Pending"
            || delivery.NextAttemptAtUtc is null
            || delivery.NextAttemptAtUtc > now
            || !delivery.RowVersion.SequenceEqual(candidate.RowVersion))
        {
            return null;
        }

        var retry = _options.Outbox.Retry;
        if (delivery.CycleStartedAtUtc is null)
        {
            delivery.CycleStartedAtUtc = now;
            delivery.CycleDeadlineUtc = now.AddSeconds(retry.MaxElapsedSeconds);
            delivery.RetryPolicySnapshot = ChildrenOutboxPolicy.SerializeSnapshot(retry);
        }

        if (delivery.CycleDeadlineUtc is not { } cycleDeadline
            || ChildrenOutboxPolicy.IsExhausted(
                delivery.CycleAttemptCount,
                now,
                cycleDeadline,
                delivery.NextAttemptAtUtc,
                retry))
        {
            delivery.State = "NeedsAttention";
            delivery.NextAttemptAtUtc = null;
            delivery.LastErrorCode = "outbox_retry_budget_exhausted";
            delivery.FailureClass = "Transient";
            delivery.FailureConfigurationRevision = retry.ConfigurationRevision;
            await SettleReplayAsync(context, delivery, "NeedsAttention", delivery.LastErrorCode, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        var attemptId = Guid.NewGuid();
        delivery.AttemptNumber = checked(delivery.AttemptNumber + 1);
        delivery.AttemptCount = checked(delivery.AttemptCount + 1);
        delivery.CycleAttemptCount = checked(delivery.CycleAttemptCount + 1);
        delivery.State = "Leased";
        delivery.LeaseId = attemptId;
        delivery.LeaseUntilUtc = now.Add(Max(MinimumLease, TimeSpan.FromSeconds(retry.AttemptTimeoutSeconds + 1)));
        delivery.ActiveAttemptId = attemptId;
        delivery.ActiveAttemptStartedAtUtc = now;
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new DispatchClaim(
            delivery.EventId,
            attemptId,
            delivery.AttemptNumber,
            delivery.RetryCycle,
            delivery.CycleAttemptCount,
            delivery.CycleDeadlineUtc!.Value,
            delivery.ActiveAttemptStartedAtUtc!.Value,
            ChildrenOutboxPolicy.AttemptTimeout(now, delivery.CycleDeadlineUtc.Value, retry));
    }

    private async Task CompleteAttemptAsync(
        DispatchClaim claim,
        string outcome,
        string? failureClass,
        string? safeCode,
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var delivery = await context.OutboxDeliveries.SingleOrDefaultAsync(
            record => record.EventId == claim.EventId,
            cancellationToken);
        if (delivery is null
            || delivery.State != "Leased"
            || delivery.LeaseId != claim.AttemptId
            || delivery.RetryCycle != claim.RetryCycle)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();
        var effectiveOutcome = outcome;
        if (outcome == "Sent")
        {
            delivery.State = "Sent";
            delivery.PublishedAtUtc = now;
            delivery.NextAttemptAtUtc = null;
            delivery.LastErrorCode = null;
            delivery.FailureClass = null;
            delivery.FailureConfigurationRevision = null;
        }
        else
        {
            delivery.FailureClass = failureClass;
            delivery.FailureConfigurationRevision = _options.Outbox.Retry.ConfigurationRevision;
            delivery.LastErrorCode = safeCode;
            var retryAt = failureClass == "Transient"
                ? ChildrenOutboxPolicy.RetryAt(now, claim.CycleAttemptCount, _options.Outbox.Retry)
                : (DateTimeOffset?)null;
            var exhausted = failureClass != "Transient"
                || ChildrenOutboxPolicy.IsExhausted(
                    claim.CycleAttemptCount,
                    now,
                    claim.CycleDeadlineUtc,
                    retryAt,
                    _options.Outbox.Retry);
            delivery.State = exhausted ? "NeedsAttention" : "Pending";
            delivery.NextAttemptAtUtc = exhausted ? null : retryAt;
            if (exhausted)
            {
                effectiveOutcome = "NeedsAttention";
            }
        }

        context.OutboxAttempts.Add(new ChildrenOutboxAttemptRecord
        {
            AttemptId = claim.AttemptId,
            EventId = claim.EventId,
            AttemptNumber = claim.AttemptNumber,
            RetryCycle = claim.RetryCycle,
            StartedAtUtc = claim.StartedAtUtc,
            EndedAtUtc = now,
            Outcome = effectiveOutcome,
            FailureClass = failureClass,
            SafeFailureCode = safeCode,
            ConfigurationRevision = failureClass is null ? null : _options.Outbox.Retry.ConfigurationRevision
        });
        delivery.LeaseId = null;
        delivery.LeaseUntilUtc = null;
        delivery.ActiveAttemptId = null;
        delivery.ActiveAttemptStartedAtUtc = null;
        if (delivery.State is "Sent" or "NeedsAttention")
        {
            await SettleReplayAsync(
                context,
                delivery,
                delivery.State == "Sent" ? "Succeeded" : "NeedsAttention",
                delivery.State == "Sent" ? null : safeCode,
                cancellationToken);
        }
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task RecoverExpiredLeaseAsync(
        DispatchCandidate candidate,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var delivery = await context.OutboxDeliveries.SingleOrDefaultAsync(
            record => record.EventId == candidate.EventId,
            cancellationToken);
        if (delivery is null
            || delivery.State != "Leased"
            || delivery.LeaseUntilUtc > now
            || !delivery.RowVersion.SequenceEqual(candidate.RowVersion))
        {
            return;
        }

        await ChildrenReplayCoordinator.RecoverLeaseInTransactionAsync(
            context,
            delivery,
            now,
            _options.Outbox.Retry);
        if (delivery.State == "NeedsAttention")
        {
            await SettleReplayAsync(
                context,
                delivery,
                "NeedsAttention",
                delivery.LastErrorCode,
                cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task MarkPreflightFailureAsync(
        DispatchCandidate candidate,
        string failureClass,
        string safeCode,
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var delivery = await context.OutboxDeliveries.SingleOrDefaultAsync(
            record => record.EventId == candidate.EventId,
            cancellationToken);
        if (delivery is null
            || delivery.State != "Pending"
            || !delivery.RowVersion.SequenceEqual(candidate.RowVersion))
        {
            return;
        }

        delivery.State = "NeedsAttention";
        delivery.NextAttemptAtUtc = null;
        delivery.FailureClass = failureClass;
        delivery.FailureConfigurationRevision = _options.Outbox.Retry.ConfigurationRevision;
        delivery.LastErrorCode = safeCode;
        await SettleReplayAsync(context, delivery, "NeedsAttention", safeCode, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Task SettleReplayAsync(
        ChildrenDbContext context,
        OutboxDeliveryRecord delivery,
        string state,
        string? safeCode,
        CancellationToken cancellationToken) =>
        ChildrenReplayState.SettleEventAsync(context, delivery, state, safeCode, cancellationToken);

    private static string Classify(Exception exception) => exception switch
    {
        EventHubsException { IsTransient: true } => "Transient",
        EventHubsException => "Configuration",
        RequestFailedException { Status: 408 or 429 } => "Transient",
        RequestFailedException { Status: >= 500 } => "Transient",
        RequestFailedException => "Configuration",
        OperationCanceledException => "Transient",
        _ => "Unexpected"
    };

    private static string SafeCode(Exception exception, string failureClass) => exception switch
    {
        EventHubsException { IsTransient: true } => "event_hub_transient_failure",
        EventHubsException => "event_hub_configuration_failure",
        RequestFailedException { Status: 408 or 429 } => "event_hub_transient_failure",
        RequestFailedException { Status: >= 500 } => "event_hub_transient_failure",
        RequestFailedException => "event_hub_configuration_failure",
        OperationCanceledException => "event_hub_attempt_timeout",
        _ => failureClass == "Unexpected" ? "event_hub_unexpected_failure" : "event_hub_failure"
    };

    private static TimeSpan Max(TimeSpan left, TimeSpan right) => left > right ? left : right;

    private sealed record DispatchCandidate(
        Guid EventId,
        Guid LetterId,
        string EventType,
        DateTimeOffset OccurredAtUtc,
        byte[] PayloadUtf8,
        string State,
        int RetryCycle,
        DateTimeOffset? NextAttemptAtUtc,
        DateTimeOffset? LeaseUntilUtc,
        byte[] RowVersion);

    private sealed record DispatchClaim(
        Guid EventId,
        Guid AttemptId,
        int AttemptNumber,
        int RetryCycle,
        int CycleAttemptCount,
        DateTimeOffset CycleDeadlineUtc,
        DateTimeOffset StartedAtUtc,
        TimeSpan AttemptTimeout);
}
