using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

internal static class ChildrenReplayState
{
    public static async Task ReconcileAsync(
        ChildrenDbContext context,
        ChildrenReplayRequestRecord request,
        CancellationToken cancellationToken)
    {
        if (request.State is "Completed" or "NeedsAttention")
        {
            return;
        }

        var itemStates = await context.ReplayItems.AsNoTracking()
            .Where(item => item.RequestId == request.RequestId)
            .Select(item => new { item.EventId, item.State })
            .ToDictionaryAsync(item => item.EventId, item => item.State, cancellationToken);
        foreach (var entry in context.ChangeTracker.Entries<ChildrenReplayItemRecord>())
        {
            if (entry.Entity.RequestId != request.RequestId)
            {
                continue;
            }

            if (entry.State == EntityState.Deleted)
            {
                itemStates.Remove(entry.Entity.EventId);
            }
            else
            {
                itemStates[entry.Entity.EventId] = entry.Entity.State;
            }
        }

        var states = itemStates.Values.ToArray();

        if (states.Length == 0 || states.All(state => state == "Succeeded"))
        {
            request.State = "Completed";
        }
        else if (states.All(state => state is "Succeeded" or "NeedsAttention"))
        {
            request.State = "NeedsAttention";
        }
        else
        {
            request.State = "Running";
        }
    }

    public static async Task SettleEventAsync(
        ChildrenDbContext context,
        OutboxDeliveryRecord delivery,
        string state,
        string? safeErrorCode,
        CancellationToken cancellationToken)
    {
        var item = await context.ReplayItems.SingleOrDefaultAsync(
            candidate => candidate.EventId == delivery.EventId
                && candidate.AssignedRetryCycle == delivery.RetryCycle
                && candidate.State == "Queued",
            cancellationToken);
        if (item is null)
        {
            return;
        }

        item.State = state;
        item.LastSafeErrorCode = safeErrorCode;
        var request = await context.ReplayRequests.SingleAsync(
            candidate => candidate.RequestId == item.RequestId,
            cancellationToken);
        await ReconcileAsync(context, request, cancellationToken);
    }
}
