using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Muflone.Persistence.Sql.Models;

namespace Pirloverflow.SaaS.Children.Infrastructure.Configurations;

public sealed class ChildrenEventStoreConfiguration : IEntityTypeConfiguration<EventStore>
{
    private const string CommitIdExpression =
        "TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId'))";
    private const string DomainEventIdExpression =
        "TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId'))";

    public void Configure(EntityTypeBuilder<EventStore> builder)
    {
        builder.ToTable("ChildrenEventStore", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_ChildrenEventStore_Version",
                "[Version] > 0");
            table.HasCheckConstraint(
                "CK_ChildrenEventStore_LogicalIdentifiers",
                "[AggregateName] <> N'letter' OR "
                + "(JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId') IS NOT NULL "
                + "AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId')) "
                + "IS NOT NULL "
                + "AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.DomainEventId')) "
                + "<> '00000000-0000-0000-0000-000000000000' "
                + "AND ([Version] <> 1 OR "
                + "(JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId') IS NOT NULL "
                + "AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId')) "
                + "IS NOT NULL "
                + "AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId')) "
                + "<> '00000000-0000-0000-0000-000000000000')))");
        });

        builder.Property(eventStore => eventStore.MessageId)
            .HasColumnType("nvarchar(36)")
            .HasMaxLength(36);
        builder.Property(eventStore => eventStore.AggregateId)
            .HasColumnType("nvarchar(36)")
            .HasMaxLength(36);
        builder.Property(eventStore => eventStore.AggregateName)
            .HasColumnType("nvarchar(250)")
            .HasMaxLength(250);
        builder.Property(eventStore => eventStore.AggregateType)
            .HasColumnType("nvarchar(250)")
            .HasMaxLength(250);
        builder.Property(eventStore => eventStore.EventType)
            .HasColumnType("nvarchar(250)")
            .HasMaxLength(250);
        builder.Property(eventStore => eventStore.Data)
            .HasColumnType("varbinary(max)");
        builder.Property(eventStore => eventStore.Metadata)
            .HasColumnType("varbinary(max)");
        builder.Property(eventStore => eventStore.Version)
            .HasColumnType("int");
        builder.Property(eventStore => eventStore.CommitPosition)
            .HasColumnType("bigint")
            .UseIdentityColumn();

        builder.Property<Guid?>("RegistrationRequestId")
            .HasColumnType("uniqueidentifier")
            .HasComputedColumnSql(CommitIdExpression, stored: true);
        builder.Property<Guid?>("DomainEventId")
            .HasColumnType("uniqueidentifier")
            .HasComputedColumnSql(DomainEventIdExpression, stored: true);

        builder.HasIndex(eventStore => new
            {
                eventStore.AggregateName,
                eventStore.AggregateId,
                eventStore.Version
            })
            .IsUnique()
            .HasDatabaseName("UX_ChildrenEventStore_AggregateVersion");
        builder.HasIndex("RegistrationRequestId")
            .IsUnique()
            .HasFilter("[AggregateName] = N'letter' AND [Version] = 1")
            .HasDatabaseName("UX_ChildrenEventStore_RegistrationRequestId");
        builder.HasIndex("DomainEventId")
            .IsUnique()
            .HasFilter("[AggregateName] = N'letter'")
            .HasDatabaseName("UX_ChildrenEventStore_DomainEventId");
        builder.HasIndex(eventStore => eventStore.CommitPosition)
            .HasDatabaseName("IX_ChildrenEventStore_CommitPosition");
    }
}

public sealed class ChildrenEventStorePositionConfiguration : IEntityTypeConfiguration<EventStorePosition>
{
    public void Configure(EntityTypeBuilder<EventStorePosition> builder)
    {
        builder.ToTable("ChildrenEventStorePosition", "dbo");
    }
}
