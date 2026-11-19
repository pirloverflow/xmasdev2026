using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
var connectionString = builder.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("The SqlServer connection string is required.");
builder.Services.AddDbContextFactory<ChildrenDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql
        .MigrationsHistoryTable("__EFMigrationsHistory_Children", "dbo")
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
        var delivery = integrationEvent is null
            ? null
            : await context.OutboxDeliveries.AsNoTracking()
                .SingleOrDefaultAsync(item => item.EventId == integrationEvent.EventId, cancellationToken);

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
                N'ChildrenOutboxDeliveries',
                N'__EFMigrationsHistory_Children')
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
            eventCount = integrationEvent is null ? 0 : 1,
            deliveryCount = delivery is null ? 0 : 1,
            letterId = letter?.LetterId,
            childName = letter?.ChildName,
            childEmail = letter?.ChildEmail,
            originalText = letter?.OriginalText,
            eventId = integrationEvent?.EventId,
            submittedAtUtc = letter?.SubmittedAtUtc,
            payloadBytes = integrationEvent?.PayloadUtf8.Length,
            deliveryState = delivery?.State,
            appliedMigrations = migrations,
            sqlServerVersion,
            tableSchemas
        });
    });
app.MapPost(
    "/test/fail-outbox-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE OR ALTER TRIGGER [dbo].[ChildrenTestFailOutboxInsert]
            ON [dbo].[ChildrenOutboxDeliveries]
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
    "/test/fail-outbox-insert",
    async (IDbContextFactory<ChildrenDbContext> contextFactory, CancellationToken cancellationToken) =>
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER IF EXISTS [dbo].[ChildrenTestFailOutboxInsert];",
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
