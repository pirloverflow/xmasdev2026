using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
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
}
