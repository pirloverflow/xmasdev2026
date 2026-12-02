using Microsoft.EntityFrameworkCore;
using Muflone.Persistence.Sql;
using Muflone.Persistence.Sql.Models;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure;

public sealed class ChildrenDbContext : EventStoreContext
{
    public ChildrenDbContext(DbContextOptions<ChildrenDbContext> options)
        : base(new DbContextOptions<EventStoreContext>(
            options.Extensions.ToDictionary(extension => extension.GetType())))
    {
    }

    public DbSet<LetterRecord> Letters => Set<LetterRecord>();

    public DbSet<RegisteredWishRecord> RegisteredWishes => Set<RegisteredWishRecord>();

    public DbSet<SubmissionRequestRecord> SubmissionRequests => Set<SubmissionRequestRecord>();

    public DbSet<LetterDomainEventRecord> DomainEvents => Set<LetterDomainEventRecord>();

    public DbSet<LetterAnalysisJobRecord> LetterAnalysisJobs => Set<LetterAnalysisJobRecord>();

    public DbSet<IntegrationEventRecord> IntegrationEvents => Set<IntegrationEventRecord>();

    public DbSet<OutboxDeliveryRecord> OutboxDeliveries => Set<OutboxDeliveryRecord>();

    public DbSet<ChildrenOutboxAttemptRecord> OutboxAttempts => Set<ChildrenOutboxAttemptRecord>();

    public DbSet<ChildrenReplayRequestRecord> ReplayRequests => Set<ChildrenReplayRequestRecord>();

    public DbSet<ChildrenReplayItemRecord> ReplayItems => Set<ChildrenReplayItemRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("dbo");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChildrenDbContext).Assembly);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.EnableSensitiveDataLogging(false);
    }

    public override int SaveChanges()
    {
        EnsureAppendOnlyEvidence();
        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAppendOnlyEvidence();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnsureAppendOnlyEvidence();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureAppendOnlyEvidence();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureAppendOnlyEvidence()
    {
        var changedEventStoreRows = ChangeTracker.Entries<EventStore>()
            .Where(entry => entry.State is EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (changedEventStoreRows.Length > 0)
        {
            throw new InvalidOperationException("Event store records are append-only.");
        }

        var changedDomainEvents = ChangeTracker.Entries<LetterDomainEventRecord>()
            .Where(entry => entry.State is EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (changedDomainEvents.Length > 0)
        {
            throw new InvalidOperationException("Domain event records are append-only.");
        }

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
