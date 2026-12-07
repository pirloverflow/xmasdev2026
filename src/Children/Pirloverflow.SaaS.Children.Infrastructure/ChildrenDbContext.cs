using Microsoft.EntityFrameworkCore;
using Muflone.Persistence.Sql;
using Muflone.Persistence.Sql.Models;

namespace Pirloverflow.SaaS.Children.Infrastructure;

public sealed class ChildrenDbContext : EventStoreContext
{
    public ChildrenDbContext(DbContextOptions<ChildrenDbContext> options)
        : base(new DbContextOptions<EventStoreContext>(
            options.Extensions.ToDictionary(extension => extension.GetType())))
    {
    }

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
    }
}
