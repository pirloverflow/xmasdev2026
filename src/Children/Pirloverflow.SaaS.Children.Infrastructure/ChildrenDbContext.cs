using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure;

public sealed class ChildrenDbContext(DbContextOptions<ChildrenDbContext> options) : DbContext(options)
{
    public DbSet<LetterRecord> Letters => Set<LetterRecord>();

    public DbSet<RegisteredWishRecord> RegisteredWishes => Set<RegisteredWishRecord>();

    public DbSet<SubmissionRequestRecord> SubmissionRequests => Set<SubmissionRequestRecord>();

    public DbSet<IntegrationEventRecord> IntegrationEvents => Set<IntegrationEventRecord>();

    public DbSet<OutboxDeliveryRecord> OutboxDeliveries => Set<OutboxDeliveryRecord>();

    public DbSet<ChildrenOutboxAttemptRecord> OutboxAttempts => Set<ChildrenOutboxAttemptRecord>();

    public DbSet<ChildrenReplayRequestRecord> ReplayRequests => Set<ChildrenReplayRequestRecord>();

    public DbSet<ChildrenReplayItemRecord> ReplayItems => Set<ChildrenReplayItemRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("dbo");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChildrenDbContext).Assembly);
    }

    public override int SaveChanges()
    {
        EnsureIntegrationEventsAreAppendOnly();
        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureIntegrationEventsAreAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnsureIntegrationEventsAreAppendOnly();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationEventsAreAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureIntegrationEventsAreAppendOnly()
    {
        var changedEvents = ChangeTracker.Entries<IntegrationEventRecord>()
            .Where(entry => entry.State is EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (changedEvents.Length > 0)
        {
            throw new InvalidOperationException("Integration event records are append-only.");
        }

        var changedAttempts = ChangeTracker.Entries<ChildrenOutboxAttemptRecord>()
            .Where(entry => entry.State is EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (changedAttempts.Length > 0)
        {
            throw new InvalidOperationException("Outbox attempt evidence is append-only.");
        }
    }
}
