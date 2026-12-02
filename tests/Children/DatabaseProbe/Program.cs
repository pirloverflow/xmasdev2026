using System.Text;
using Microsoft.EntityFrameworkCore;
using Muflone.Persistence.Sql.Models;
using Pirloverflow.SaaS.Children.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
var connectionString = builder.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("The SqlServer connection string is required.");
builder.Services.AddDbContextFactory<ChildrenDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql
        .MigrationsHistoryTable("ChildrenEfMigrationsHistory", "dbo")
        .MigrationsAssembly("Pirloverflow.SaaS.Migrations")));

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapGet(
    "/snapshot/{requestId:guid}",
    async (Guid requestId, IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var request = await context.SubmissionRequests.AsNoTracking()
            .SingleOrDefaultAsync(item => item.RequestId == requestId, cancellationToken);
        var letter = request is null
            ? null
            : await context.Letters.AsNoTracking()
                .SingleOrDefaultAsync(item => item.LetterId == request.LetterId, cancellationToken);
        var integrationEvent = request is null
            ? null
            : await context.IntegrationEvents.AsNoTracking()
                .SingleOrDefaultAsync(item => item.RequestId == requestId, cancellationToken);
        var domainEventCount = request is null
            ? 0
            : await context.DomainEvents.AsNoTracking()
                .CountAsync(item => item.RequestId == requestId, cancellationToken);
        var analysisJobCount = request is null
            ? 0
            : await context.LetterAnalysisJobs.AsNoTracking()
                .CountAsync(item => item.LetterId == request.LetterId, cancellationToken);
        var eventStoreCount = await context.Set<EventStore>().AsNoTracking()
            .CountAsync(
                item => EF.Property<Guid?>(item, "RegistrationRequestId") == requestId,
                cancellationToken);
        var domainEvent = request is null
            ? null
            : await context.DomainEvents.AsNoTracking()
                .SingleOrDefaultAsync(item => item.RequestId == requestId, cancellationToken);
        var analysisJob = request is null
            ? null
            : await context.LetterAnalysisJobs.AsNoTracking()
                .SingleOrDefaultAsync(item => item.LetterId == request.LetterId, cancellationToken);
        await context.Database.OpenConnectionAsync(cancellationToken);
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128));";
        var sqlServerVersion = (string?)await command.ExecuteScalarAsync(cancellationToken);

        await using var tablesCommand = context.Database.GetDbConnection().CreateCommand();
        tablesCommand.CommandText =
            """
            SELECT TABLE_SCHEMA + N'.' + TABLE_NAME
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_NAME IN (
                N'ChildrenLetters',
                N'ChildrenSubmissionRequests',
                N'ChildrenIntegrationEvents',
                N'ChildrenDomainEvents',
                N'ChildrenEventStore',
                N'ChildrenEventStorePosition',
                N'ChildrenLetterAnalysisJobs',
                N'ChildrenEfMigrationsHistory')
            ORDER BY TABLE_NAME
            """;
        await using var reader = await tablesCommand.ExecuteReaderAsync(cancellationToken);
        var tableSchemas = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            tableSchemas.Add(reader.GetString(0));
        }

        await reader.DisposeAsync();
        await context.Database.CloseConnectionAsync();

        var migrations = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
        return Results.Ok(new
        {
            requestId,
            requestCount = request is null ? 0 : 1,
            letterCount = letter is null ? 0 : 1,
            integrationEventCount = integrationEvent is null ? 0 : 1,
            domainEventCount,
            analysisJobCount,
            eventStoreCount,
            letterId = letter?.LetterId,
            childName = letter?.ChildName,
            childEmail = letter?.ChildEmail,
            originalText = letter?.OriginalText,
            eventId = integrationEvent?.EventId,
            domainEventId = domainEvent?.DomainEventId,
            plannedIntegrationEventId = analysisJob?.PlannedIntegrationEventId,
            analysisState = analysisJob?.State,
            requestBodyHash = request?.RequestBodyHash,
            submittedAtUtc = letter?.SubmittedAtUtc,
            payloadBytes = integrationEvent is null
                ? (int?)null
                : Encoding.UTF8.GetByteCount(integrationEvent.PayloadJson),
            appliedMigrations = migrations,
            sqlServerVersion,
            tableSchemas
        });
    });
app.MapPost(
    "/test/fail-projection-domain-event-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE OR ALTER TRIGGER [dbo].[ChildrenTestFailDomainEventInsert]
            ON [dbo].[ChildrenDomainEvents]
            INSTEAD OF INSERT
            AS
            BEGIN
                THROW 51000, 'Controlled integration-test rollback.', 1;
            END
            """,
            cancellationToken);
        return Results.NoContent();
    });
app.MapDelete(
    "/test/fail-projection-domain-event-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER IF EXISTS [dbo].[ChildrenTestFailDomainEventInsert];",
            cancellationToken);
        return Results.NoContent();
    });
app.MapPost(
    "/test/fail-event-store-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE OR ALTER TRIGGER [dbo].[ChildrenTestFailEventStoreInsert]
            ON [dbo].[ChildrenEventStore]
            AFTER INSERT
            AS
            BEGIN
                THROW 51001, 'Controlled integration-test rollback.', 1;
            END
            """,
            cancellationToken);
        return Results.NoContent();
    });
app.MapDelete(
    "/test/fail-event-store-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER IF EXISTS [dbo].[ChildrenTestFailEventStoreInsert];",
            cancellationToken);
        return Results.NoContent();
    });
app.MapPost(
    "/test/fail-event-store-position-advance",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE OR ALTER TRIGGER [dbo].[ChildrenTestFailEventStorePositionAdvance]
            ON [dbo].[ChildrenEventStorePosition]
            AFTER INSERT, UPDATE
            AS
            BEGIN
                THROW 51002, 'Controlled integration-test position failure.', 1;
            END
            """,
            cancellationToken);
        return Results.NoContent();
    });
app.MapDelete(
    "/test/fail-event-store-position-advance",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER IF EXISTS [dbo].[ChildrenTestFailEventStorePositionAdvance];",
            cancellationToken);
        return Results.NoContent();
    });
app.MapPost(
    "/test/slow-letter-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE OR ALTER TRIGGER [dbo].[ChildrenTestSlowLetterInsert]
            ON [dbo].[ChildrenLetters]
            AFTER INSERT
            AS
            BEGIN
                WAITFOR DELAY '00:00:03';
            END
            """,
            cancellationToken);
        return Results.NoContent();
    });
app.MapDelete(
    "/test/slow-letter-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER IF EXISTS [dbo].[ChildrenTestSlowLetterInsert];",
            cancellationToken);
        return Results.NoContent();
    });
app.Run();
