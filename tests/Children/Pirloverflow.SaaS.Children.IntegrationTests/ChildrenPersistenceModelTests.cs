using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Muflone.Persistence.Sql;
using Muflone.Persistence.Sql.Models;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class ChildrenPersistenceModelTests
{
    [Fact]
    public void Migrations_create_children_tables_once_and_match_the_runtime_model()
    {
        using var context = CreateContext();
        var assembly = context.GetService<IMigrationsAssembly>();
        var createdTables = assembly.Migrations.Values
            .Select(migration => assembly.CreateMigration(migration, context.Database.ProviderName!))
            .SelectMany(migration => migration.UpOperations)
            .OfType<CreateTableOperation>()
            .ToArray();

        Assert.Single(createdTables, table => table.Name == "ChildrenLetters");
        Assert.Single(createdTables, table => table.Name == "ChildrenIntegrationEvents");
        Assert.Single(createdTables, table => table.Name == "ChildrenDomainEvents");
        Assert.Single(createdTables, table => table.Name == "ChildrenEventStore");
        Assert.Single(createdTables, table => table.Name == "ChildrenEventStorePosition");
        Assert.Single(createdTables, table => table.Name == "ChildrenLetterAnalysisJobs");
        Assert.Single(createdTables, table => table.Name == "ChildrenOutboxAttempts");
        Assert.Single(createdTables, table => table.Name == "ChildrenOutboxDeliveries");
        Assert.Single(createdTables, table => table.Name == "ChildrenRegisteredWishes");
        Assert.Single(createdTables, table => table.Name == "ChildrenReplayItems");
        Assert.Single(createdTables, table => table.Name == "ChildrenReplayRequests");
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Model_maps_children_records_to_dbo_with_required_constraints()
    {
        using var context = CreateContext();
        var model = context.Model;

        var letter = model.FindEntityType(typeof(LetterRecord))!;
        Assert.Equal("dbo", letter.GetSchema());
        Assert.Equal("ChildrenLetters", letter.GetTableName());
        Assert.Equal("nvarchar(max)", letter.FindProperty(nameof(LetterRecord.ChildName))!.GetColumnType());
        Assert.Equal("nvarchar(max)", letter.FindProperty(nameof(LetterRecord.ChildEmail))!.GetColumnType());
        Assert.Equal("nvarchar(max)", letter.FindProperty(nameof(LetterRecord.OriginalText))!.GetColumnType());
        Assert.Equal(1, letter.FindProperty(nameof(LetterRecord.AggregateVersion))!.GetDefaultValue());

        var request = model.FindEntityType(typeof(SubmissionRequestRecord))!;
        Assert.Equal("ChildrenSubmissionRequests", request.GetTableName());
        Assert.Contains(request.GetIndexes(), index =>
            index.IsUnique && index.Properties.Single().Name == nameof(SubmissionRequestRecord.LetterId));
        Assert.All(request.GetForeignKeys(), foreignKey =>
            Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior));

        var integrationEvent = model.FindEntityType(typeof(IntegrationEventRecord))!;
        Assert.Equal("ChildrenIntegrationEvents", integrationEvent.GetTableName());
        Assert.Equal("nvarchar(max)", integrationEvent.FindProperty(nameof(IntegrationEventRecord.PayloadJson))!.GetColumnType());
        Assert.All(integrationEvent.GetForeignKeys(), foreignKey =>
            Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior));
        Assert.Contains(
            model.GetEntityTypes(),
            entityType => entityType.GetTableName() == "ChildrenOutboxDeliveries");

        var domainEvent = model.FindEntityType(typeof(LetterDomainEventRecord))!;
        Assert.Equal("dbo", domainEvent.GetSchema());
        Assert.Equal("ChildrenDomainEvents", domainEvent.GetTableName());
        Assert.Equal("nvarchar(max)", domainEvent.FindProperty(nameof(LetterDomainEventRecord.PayloadJson))!.GetColumnType());
        Assert.Contains(domainEvent.GetIndexes(), index =>
            index.IsUnique && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(LetterDomainEventRecord.LetterId), nameof(LetterDomainEventRecord.StreamVersion)]));
        Assert.Contains(domainEvent.GetIndexes(), index =>
            index.IsUnique && index.Properties.Single().Name == nameof(LetterDomainEventRecord.RequestId));
        Assert.Contains(domainEvent.GetForeignKeys(), foreignKey =>
            foreignKey.Properties.Single().Name == nameof(LetterDomainEventRecord.LetterId)
            && foreignKey.PrincipalEntityType.ClrType == typeof(LetterRecord));
        Assert.Contains(domainEvent.GetForeignKeys(), foreignKey =>
            foreignKey.Properties.Single().Name == nameof(LetterDomainEventRecord.RequestId)
            && foreignKey.PrincipalEntityType.ClrType == typeof(SubmissionRequestRecord));

        var analysisJob = model.FindEntityType(typeof(LetterAnalysisJobRecord))!;
        Assert.Equal("dbo", analysisJob.GetSchema());
        Assert.Equal("ChildrenLetterAnalysisJobs", analysisJob.GetTableName());
        Assert.Contains(analysisJob.GetIndexes(), index =>
            index.IsUnique && index.Properties.Single().Name == nameof(LetterAnalysisJobRecord.LetterId));
        Assert.Contains(analysisJob.GetIndexes(), index =>
            index.IsUnique && index.Properties.Single().Name == nameof(LetterAnalysisJobRecord.PlannedIntegrationEventId));
        Assert.Contains(analysisJob.GetIndexes(), index =>
            index.Properties.Select(property => property.Name).SequenceEqual([
                nameof(LetterAnalysisJobRecord.State),
                nameof(LetterAnalysisJobRecord.NextAttemptAtUtc),
                nameof(LetterAnalysisJobRecord.LeaseUntilUtc)]));

        var eventStore = model.FindEntityType(typeof(EventStore))!;
        Assert.Equal("dbo", eventStore.GetSchema());
        Assert.Equal("ChildrenEventStore", eventStore.GetTableName());
        Assert.Equal("nvarchar(36)", eventStore.FindProperty(nameof(EventStore.MessageId))!.GetColumnType());
        Assert.Equal("nvarchar(36)", eventStore.FindProperty(nameof(EventStore.AggregateId))!.GetColumnType());
        Assert.Equal("varbinary(max)", eventStore.FindProperty(nameof(EventStore.Data))!.GetColumnType());
        Assert.Equal("varbinary(max)", eventStore.FindProperty(nameof(EventStore.Metadata))!.GetColumnType());
        Assert.Equal(
            "TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId'))",
            eventStore.FindProperty("RegistrationRequestId")!.GetComputedColumnSql());
        Assert.Equal(
            "TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId'))",
            eventStore.FindProperty("DomainEventId")!.GetComputedColumnSql());
        Assert.Contains(eventStore.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(EventStore.AggregateName), nameof(EventStore.AggregateId), nameof(EventStore.Version)]));
        Assert.Contains(eventStore.GetIndexes(), index =>
            index.IsUnique && index.Properties.Single().Name == "RegistrationRequestId"
            && index.GetFilter()!.Contains("[Version] = 1", StringComparison.Ordinal));
        Assert.Contains(eventStore.GetIndexes(), index =>
            index.IsUnique && index.Properties.Single().Name == "DomainEventId");
        var eventStoreDesignTime = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(EventStore))!;
        var logicalIdentifiers = Assert.Single(
            eventStoreDesignTime.GetCheckConstraints(),
            constraint => constraint.Name == "CK_ChildrenEventStore_LogicalIdentifiers");
        Assert.Contains("TRY_CONVERT(uniqueidentifier", logicalIdentifiers.Sql, StringComparison.Ordinal);
        Assert.Contains("IS NOT NULL", logicalIdentifiers.Sql, StringComparison.Ordinal);
        Assert.Equal("ChildrenEventStorePosition", model.FindEntityType(typeof(EventStorePosition))!.GetTableName());
    }

    [Fact]
    public async Task Package_context_alias_and_factory_share_the_children_model_without_sensitive_logging_or_dispatcher()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:SqlServer"] =
                    "Server=(local);Database=Children;Trusted_Connection=True;TrustServerCertificate=True"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddChildrenPersistence(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var childrenContext = scope.ServiceProvider.GetRequiredService<ChildrenDbContext>();
        var eventStoreContext = scope.ServiceProvider.GetRequiredService<EventStoreContext>();
        Assert.Same(childrenContext, eventStoreContext);

        var options = childrenContext.GetService<IDbContextOptions>();
        var coreOptions = Assert.Single(options.Extensions.OfType<CoreOptionsExtension>());
        Assert.False(coreOptions.IsSensitiveDataLoggingEnabled);

        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ChildrenDbContext>>();
        await using var factoryContext = await factory.CreateDbContextAsync();
        Assert.IsType<ChildrenDbContext>(factoryContext);
        Assert.Equal(childrenContext.Model.GetEntityTypes().Select(entity => entity.Name).Order(),
            factoryContext.Model.GetEntityTypes().Select(entity => entity.Name).Order());

        Assert.DoesNotContain(
            provider.GetServices<IHostedService>(),
            service => service.GetType().Name.Contains("EventDispatcher", StringComparison.Ordinal));
    }

    [Fact]
    public void Integration_event_records_cannot_be_updated_or_deleted()
    {
        using var context = CreateContext();
        var record = NewIntegrationEventRecord();
        context.IntegrationEvents.Add(record);
        context.Entry(record).State = EntityState.Modified;

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public async Task Integration_event_records_cannot_be_updated_or_deleted_asynchronously()
    {
        await using var context = CreateContext();
        var record = NewIntegrationEventRecord();
        context.IntegrationEvents.Add(record);
        context.Entry(record).State = EntityState.Deleted;

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public void Domain_event_records_cannot_be_updated_or_deleted()
    {
        using var context = CreateContext();
        var record = NewDomainEventRecord();
        context.DomainEvents.Add(record);
        context.Entry(record).State = EntityState.Modified;

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public async Task Domain_event_records_cannot_be_updated_or_deleted_asynchronously()
    {
        await using var context = CreateContext();
        var record = NewDomainEventRecord();
        context.DomainEvents.Add(record);
        context.Entry(record).State = EntityState.Deleted;

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public void Event_store_records_cannot_be_updated_or_deleted()
    {
        using var context = CreateContext();
        var record = (EventStore)Activator.CreateInstance(typeof(EventStore), nonPublic: true)!;
        context.Set<EventStore>().Add(record);
        context.Entry(record).State = EntityState.Modified;

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public async Task Event_store_records_cannot_be_updated_or_deleted_asynchronously()
    {
        await using var context = CreateContext();
        var record = (EventStore)Activator.CreateInstance(typeof(EventStore), nonPublic: true)!;
        context.Set<EventStore>().Add(record);
        context.Entry(record).State = EntityState.Deleted;

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
    }

    private static ChildrenDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ChildrenDbContext>()
            .UseSqlServer(
                "Server=(local);Database=Children;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsAssembly("Pirloverflow.SaaS.Migrations"))
            .Options;
        return new ChildrenDbContext(options);
    }

    private static IntegrationEventRecord NewIntegrationEventRecord() => new()
    {
        EventType = "children.letter-submitted.v1",
        PayloadJson = "{}",
        EventId = Guid.NewGuid(),
        LetterId = Guid.NewGuid(),
        RequestId = Guid.NewGuid(),
        OccurredAtUtc = DateTimeOffset.UtcNow
    };

    private static LetterDomainEventRecord NewDomainEventRecord() => new()
    {
        DomainEventId = Guid.NewGuid(),
        LetterId = Guid.NewGuid(),
        RequestId = Guid.NewGuid(),
        StreamVersion = 1,
        EventType = "children.letter-registered.v1",
        SchemaVersion = 1,
        OccurredAtUtc = DateTimeOffset.UtcNow,
        PayloadJson = "{}"
    };
}
