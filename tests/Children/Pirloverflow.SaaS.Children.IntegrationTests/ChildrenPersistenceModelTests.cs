using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class ChildrenPersistenceModelTests
{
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
        Assert.Equal("varbinary(max)", integrationEvent.FindProperty(nameof(IntegrationEventRecord.PayloadUtf8))!.GetColumnType());
        Assert.Equal(131072, integrationEvent.FindProperty(nameof(IntegrationEventRecord.PayloadUtf8))!.GetMaxLength());
        Assert.All(integrationEvent.GetForeignKeys(), foreignKey =>
            Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior));

        var delivery = model.FindEntityType(typeof(OutboxDeliveryRecord))!;
        Assert.Equal("ChildrenOutboxDeliveries", delivery.GetTableName());
        Assert.True(delivery.FindProperty(nameof(OutboxDeliveryRecord.RowVersion))!.IsConcurrencyToken);
        Assert.All(delivery.GetForeignKeys(), foreignKey =>
            Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior));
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
            .UseSqlServer("Server=(local);Database=Children;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new ChildrenDbContext(options);
    }

    private static IntegrationEventRecord NewIntegrationEventRecord() => new()
    {
        EventType = "children.letter-submitted.v1",
        PayloadUtf8 = [],
        EventId = Guid.NewGuid(),
        LetterId = Guid.NewGuid(),
        RequestId = Guid.NewGuid(),
        OccurredAtUtc = DateTimeOffset.UtcNow
    };
}
