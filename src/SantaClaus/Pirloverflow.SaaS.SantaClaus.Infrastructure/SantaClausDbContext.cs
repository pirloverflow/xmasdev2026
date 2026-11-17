using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure;

public sealed class SantaClausDbContext(DbContextOptions<SantaClausDbContext> options) : DbContext(options)
{
    public DbSet<SantaClausLetterRecord> Letters => Set<SantaClausLetterRecord>();

    public DbSet<SantaClausWishRecord> Wishes => Set<SantaClausWishRecord>();

    public DbSet<SantaClausInboxRecord> Inbox => Set<SantaClausInboxRecord>();

    public DbSet<SantaClausQuarantineRecord> Quarantine => Set<SantaClausQuarantineRecord>();

    public DbSet<SantaClausEvaluationJobRecord> EvaluationJobs => Set<SantaClausEvaluationJobRecord>();

    public DbSet<SantaClausHistoryRecord> History => Set<SantaClausHistoryRecord>();

    public DbSet<SantaClausOutboxRecord> Outbox => Set<SantaClausOutboxRecord>();

    public DbSet<SantaClausDeliveryAttemptRecord> DeliveryAttempts => Set<SantaClausDeliveryAttemptRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("dbo");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SantaClausDbContext).Assembly);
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
        if (ChangeTracker.Entries<SantaClausHistoryRecord>()
                .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<SantaClausDeliveryAttemptRecord>()
                .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("SantaClaus history and delivery attempts are append-only.");
        }

        foreach (var entry in ChangeTracker.Entries<SantaClausOutboxRecord>()
                     .Where(entry => entry.State == EntityState.Modified))
        {
            foreach (var property in new[]
                     {
                         nameof(SantaClausOutboxRecord.EventId),
                         nameof(SantaClausOutboxRecord.LetterId),
                         nameof(SantaClausOutboxRecord.WishId),
                         nameof(SantaClausOutboxRecord.BusinessCausationId),
                         nameof(SantaClausOutboxRecord.EventType),
                         nameof(SantaClausOutboxRecord.Destination),
                         nameof(SantaClausOutboxRecord.BodyUtf8),
                         nameof(SantaClausOutboxRecord.TraceParent),
                         nameof(SantaClausOutboxRecord.TraceState),
                         nameof(SantaClausOutboxRecord.CreatedAtUtc),
                         nameof(SantaClausOutboxRecord.CommittedCaseVersion)
                     })
            {
                if (entry.Property(property).IsModified)
                {
                    throw new InvalidOperationException("SantaClaus outbox facts are immutable.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<SantaClausQuarantineRecord>()
                     .Where(entry => entry.State == EntityState.Modified))
        {
            foreach (var property in new[]
                     {
                         nameof(SantaClausQuarantineRecord.Namespace),
                         nameof(SantaClausQuarantineRecord.Entity),
                         nameof(SantaClausQuarantineRecord.PartitionId),
                         nameof(SantaClausQuarantineRecord.SequenceNumber),
                         nameof(SantaClausQuarantineRecord.OriginalBytes),
                         nameof(SantaClausQuarantineRecord.MetadataJson),
                         nameof(SantaClausQuarantineRecord.PayloadHash),
                         nameof(SantaClausQuarantineRecord.FirstSeenAtUtc)
                     })
            {
                if (entry.Property(property).IsModified)
                {
                    throw new InvalidOperationException("Quarantine evidence is immutable.");
                }
            }
        }
    }
}
