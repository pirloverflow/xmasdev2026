using System.Text.Json;
using System.Text;
using Azure.Messaging.EventHubs.Producer;
using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Muflone;
using Muflone.Messages.Events;
using Muflone.Persistence;
using Muflone.Persistence.Sql;
using Muflone.Persistence.Sql.Dispatcher;
using Muflone.Persistence.Sql.Helpers;
using Muflone.Persistence.Sql.Models;
using Muflone.Persistence.Sql.Persistence;
using Muflone.Transport.Azure.Models;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Analysis;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.Children.WebApi.Health;
using Pirloverflow.SaaS.Migrations.Children;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class ChildrenPersistenceModelTests
{
    [Fact]
    public void Runtime_model_contains_only_the_Muflone_event_store()
    {
        using var context = CreateContext();

        Assert.Equal(
            new[] { typeof(EventStore), typeof(EventStorePosition) }.OrderBy(type => type.FullName),
            context.Model.GetEntityTypes().Select(entity => entity.ClrType).OrderBy(type => type.FullName));
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Cleanup_migration_drops_the_obsolete_registration_and_publication_tables()
    {
        using var context = CreateContext();
        var assembly = context.GetService<IMigrationsAssembly>();
        var cleanup = assembly.Migrations
            .Single(pair => pair.Key.EndsWith("_ChildrenRegistrationOnly", StringComparison.Ordinal));
        var migration = assembly.CreateMigration(cleanup.Value, context.Database.ProviderName!);
        var droppedTables = migration.UpOperations
            .OfType<DropTableOperation>()
            .Select(operation => operation.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.True(droppedTables.SetEquals(
        [
            "ChildrenDomainEvents",
            "ChildrenIntegrationEvents",
            "ChildrenLetterAnalysisJobs",
            "ChildrenLetters",
            "ChildrenOutboxAttempts",
            "ChildrenOutboxDeliveries",
            "ChildrenRegisteredWishes",
            "ChildrenReplayItems",
            "ChildrenReplayRequests",
            "ChildrenSubmissionRequests"
        ]));
    }

    [Fact]
    public void Event_store_mapping_preserves_append_only_storage_and_registered_request_uniqueness()
    {
        using var context = CreateContext();
        var eventStore = context.Model.FindEntityType(typeof(EventStore))!;

        Assert.Equal("dbo", eventStore.GetSchema());
        Assert.Equal("ChildrenEventStore", eventStore.GetTableName());
        Assert.Equal("nvarchar(36)", eventStore.FindProperty(nameof(EventStore.MessageId))!.GetColumnType());
        Assert.Equal("nvarchar(36)", eventStore.FindProperty(nameof(EventStore.AggregateId))!.GetColumnType());
        Assert.Equal("varbinary(max)", eventStore.FindProperty(nameof(EventStore.Data))!.GetColumnType());
        Assert.Equal("varbinary(max)", eventStore.FindProperty(nameof(EventStore.Metadata))!.GetColumnType());
        Assert.Contains(eventStore.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(EventStore.AggregateName), nameof(EventStore.AggregateId), nameof(EventStore.Version)]));
        Assert.Contains(eventStore.GetIndexes(), index =>
            index.IsUnique && index.Properties.Single().Name == "RegistrationRequestId"
            && index.GetFilter()!.Contains("[Version] = 1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Persistence_registration_uses_the_package_context_and_keeps_only_the_live_listener()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] =
                "Server=(local);Database=Children;Trusted_Connection=True;TrustServerCertificate=True",
            ["Muflone:EventHub:EventHubConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:EventHub:EventHubName"] = "children-domain-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "children-analysis",
            ["Muflone:EventHub:BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["Muflone:EventHub:BlobStorageContainerName"] = "children-domain-checkpoints"
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHostedService<UnrelatedHostedService>();
        services.AddChildrenPersistence(configuration);

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IDomainEventHandlerAsync<LetterRegistered>)
            && descriptor.Lifetime == ServiceLifetime.Scoped);
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(UnrelatedHostedService));
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(EventHubListenerHostedService));
        Assert.DoesNotContain(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(EventDispatcherHostedService));
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType?.Name == "EventStoreSchemaInitializerHostedService");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var eventStoreContext = scope.ServiceProvider.GetRequiredService<EventStoreContext>();
        Assert.IsType<EventStoreContext>(eventStoreContext);
        Assert.IsType<EventStoreRepository>(scope.ServiceProvider.GetRequiredService<IRepository>());
        Assert.IsType<ChildrenDomainEventBus>(scope.ServiceProvider.GetRequiredService<Muflone.IEventBus>());
        Assert.Equal("children-domain-events",
            scope.ServiceProvider.GetRequiredService<EventHubParameters>().EventHubName);

        var options = eventStoreContext.GetService<IDbContextOptions>();
        var coreOptions = Assert.Single(options.Extensions.OfType<CoreOptionsExtension>());
        Assert.False(coreOptions.IsSensitiveDataLoggingEnabled);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Analyzer_requires_an_explicit_api_key(string? apiKey)
    {
        var configuration = AnalysisConfiguration(apiKey);
        var services = new ServiceCollection().AddLogging();
        services.AddChildrenPersistence(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            scope.ServiceProvider.GetRequiredService<ILetterWishAnalyzer>());

        Assert.Contains("Children:Analysis:ApiKey", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Analyzer_resolves_with_an_explicit_api_key()
    {
        var configuration = AnalysisConfiguration("synthetic-key");
        var services = new ServiceCollection().AddLogging();
        services.AddChildrenPersistence(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        Assert.IsType<AgentLetterWishAnalyzer>(scope.ServiceProvider.GetRequiredService<ILetterWishAnalyzer>());
    }

    private static ConfigurationManager AnalysisConfiguration(string? apiKey)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] = "Server=(local);Database=Children;Trusted_Connection=True",
            ["Muflone:EventHub:EventHubConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:EventHub:EventHubName"] = "test-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "test",
            ["Muflone:EventHub:BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["Muflone:EventHub:BlobStorageContainerName"] = "test-checkpoints",
            ["Children:Analysis:Endpoint"] = "https://example.invalid",
            ["Children:Analysis:Deployment"] = "test-deployment",
            ["Children:Analysis:ApiKey"] = apiKey
        });
        return configuration;
    }

    [Theory]
    [InlineData("Muflone:SqlStore:ConnectionString")]
    [InlineData("Muflone:EventHub:EventHubConnectionString")]
    [InlineData("Muflone:EventHub:EventHubName")]
    [InlineData("Muflone:EventHub:EventHubConsumerGroup")]
    [InlineData("Muflone:EventHub:BlobStorageConnectionString")]
    [InlineData("Muflone:EventHub:BlobStorageContainerName")]
    public void Persistence_registration_rejects_missing_or_blank_configuration(string missingKey)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] =
                "Server=(local);Database=Children;Trusted_Connection=True;TrustServerCertificate=True",
            ["Muflone:EventHub:EventHubConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:EventHub:EventHubName"] = "children-domain-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "children-analysis",
            ["Muflone:EventHub:BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["Muflone:EventHub:BlobStorageContainerName"] = "children-domain-checkpoints"
        });
        configuration[missingKey] = "  ";

        var exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddChildrenPersistence(configuration));
        Assert.Contains(missingKey, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Persistence_registration_binds_Muflone_settings_directly()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] =
                "Server=(local);Database=Children;Trusted_Connection=True;TrustServerCertificate=True",
            ["ConnectionStrings:SqlServer"] =
                "Server=(local);Database=Other;Trusted_Connection=True;TrustServerCertificate=True",
            ["Muflone:EventHub:EventHubConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:EventHub:BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["Muflone:EventHub:EventHubName"] = "children-domain-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "children-analysis",
            ["Muflone:EventHub:BlobStorageContainerName"] = "children-domain-checkpoints"
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddChildrenPersistence(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var parameters = provider.GetRequiredService<EventHubParameters>();
        var sql = new SqlConnectionStringBuilder(
            scope.ServiceProvider.GetRequiredService<EventStoreContext>().Database.GetConnectionString());
        Assert.Equal("(local)", sql.DataSource);
        Assert.Equal("Children", sql.InitialCatalog);
        Assert.True(sql.IntegratedSecurity);
        Assert.Equal(configuration["Muflone:EventHub:EventHubConnectionString"], parameters.EventHubConnectionString);
        Assert.Equal(configuration["Muflone:EventHub:EventHubName"], parameters.EventHubName);
        Assert.Equal(configuration["Muflone:EventHub:EventHubConsumerGroup"], parameters.EventHubConsumerGroup);
        Assert.Equal(configuration["Muflone:EventHub:BlobStorageConnectionString"], parameters.BlobStorageConnectionString);
        Assert.Equal(configuration["Muflone:EventHub:BlobStorageContainerName"], parameters.BlobStorageContainerName);
    }

    [Fact]
    public async Task Azure_transport_is_optional_and_preserves_the_domain_event_bus()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:ServiceBus:Enabled"] = "true",
            ["Muflone:ServiceBus:ConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:ServiceBus:ClientId"] = "children-test"
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IEventBus, ChildrenDomainEventBus>();
        services.AddChildrenAzureTransport(configuration);

        await using var provider = services.BuildServiceProvider();
        Assert.IsType<ChildrenDomainEventBus>(provider.GetRequiredService<IEventBus>());
        Assert.Single(provider.GetServices<IEventBus>());
        Assert.IsType<Muflone.Transport.Azure.ServiceBus>(provider.GetRequiredService<Muflone.Persistence.IServiceBus>());
        Assert.Equal("children-test", provider.GetRequiredService<AzureServiceBusConfiguration>().ClientId);
    }

    [Fact]
    public async Task Publisher_resolves_muflone_transport_without_replacing_domain_bus()
    {
        var configuration = AnalysisConfiguration("synthetic-key");
        configuration["Muflone:ServiceBus:Enabled"] = "true";
        configuration["Muflone:ServiceBus:ConnectionString"] =
            "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==";
        configuration["Muflone:ServiceBus:ClientId"] = "children-test";
        var services = new ServiceCollection().AddLogging();
        services.AddChildrenPersistence(configuration);
        services.AddChildrenAzureTransport(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        Assert.IsType<ChildrenDomainEventBus>(scope.ServiceProvider.GetRequiredService<IEventBus>());
        Assert.IsType<ServiceBusAnalyzedLetterPublisher>(
            scope.ServiceProvider.GetRequiredService<IAnalyzedLetterPublisher>());
    }

    [Fact]
    public void Azure_transport_disabled_does_not_require_a_connection()
    {
        var services = new ServiceCollection();
        services.AddChildrenAzureTransport(new ConfigurationManager());
        Assert.DoesNotContain(services, descriptor =>
            descriptor.ServiceType == typeof(Muflone.Persistence.IServiceBus));
    }

    [Theory]
    [InlineData("ConnectionString")]
    [InlineData("ClientId")]
    public void Azure_transport_enabled_rejects_missing_settings(string missing)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:ServiceBus:Enabled"] = "true",
            ["Muflone:ServiceBus:ConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:ServiceBus:ClientId"] = "children-test"
        });
        configuration[$"Muflone:ServiceBus:{missing}"] = null;
        var exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddChildrenAzureTransport(configuration));
        Assert.Contains($"Muflone:ServiceBus:{missing}", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Muflone_CES_deserializes_the_registered_letter_and_its_identity()
    {
        var original = new LetterRegistered(
            Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
            "Demo", "demo@example.invalid", "Un trenino", DateTimeOffset.UtcNow, 1);
        var serialized = RepositoryHelper.ToEventData(Guid.NewGuid(), original, new Dictionary<string, object>());
        var cloudEvent = new ResolvedCloudEvent(
            Convert.ToHexString(Encoding.UTF8.GetBytes(serialized.Metadata)),
            Convert.ToHexString(Encoding.UTF8.GetBytes(serialized.Data)));

        var decoded = Assert.IsType<LetterRegistered>(RepositoryHelper.DeserializeCloudEvent(cloudEvent));
        Assert.Equal(original.LetterId.Value, decoded.AggregateId.Value);
        Assert.Equal(original.MessageId, decoded.MessageId);
        Assert.Equal(original.OriginalText, decoded.OriginalText);
    }

    [ExistingMufloneStoreFact]
    public async Task Existing_Muflone_store_persists_a_synthetic_fact()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL"),
            ["Muflone:EventHub:EventHubConnectionString"] = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_EVENTHUB"),
            ["Muflone:EventHub:EventHubName"] = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_EVENTHUB_NAME"),
            ["Muflone:EventHub:EventHubConsumerGroup"] = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_CONSUMER_GROUP"),
            ["Muflone:EventHub:BlobStorageConnectionString"] = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_BLOB"),
            ["Muflone:EventHub:BlobStorageContainerName"] = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_CONTAINER")
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddChildrenPersistence(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var letter = Letter.Register(new LetterId(Guid.NewGuid().ToString("D")), Guid.NewGuid(),
            Guid.NewGuid(), "Demo", "demo@example.invalid", "Un trenino", DateTimeOffset.UtcNow);
        await scope.ServiceProvider.GetRequiredService<IRepository>()
            .SaveAsync(letter, Guid.NewGuid(), CancellationToken.None);
        var context = scope.ServiceProvider.GetRequiredService<EventStoreContext>();
        Assert.Single(await context.Set<EventStore>()
            .Where(row => row.AggregateId == letter.LetterId.Value)
            .ToListAsync());
    }

    [DedicatedMufloneSqlFact]
    public async Task Package_bootstraps_an_append_only_store_and_persists_a_fact()
    {
        var connectionString = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL")!;
        var sql = new SqlConnectionStringBuilder(connectionString);
        Assert.StartsWith("children_demo_test_", sql.InitialCatalog, StringComparison.Ordinal);

        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] = connectionString,
            ["Muflone:EventHub:EventHubConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:EventHub:EventHubName"] = "children-domain-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "children-analysis",
            ["Muflone:EventHub:BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["Muflone:EventHub:BlobStorageContainerName"] = "children-domain-checkpoints"
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddChildrenPersistence(configuration);
        var initializerType = services.Single(descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType?.Name == "EventStoreSchemaInitializerHostedService")
            .ImplementationType!;
        await using var provider = services.BuildServiceProvider();
        var initializer = (IHostedService)ActivatorUtilities.CreateInstance(provider, initializerType);
        await initializer.StartAsync(CancellationToken.None);

        var letter = Letter.Register(new LetterId(Guid.NewGuid().ToString("D")), Guid.NewGuid(),
            Guid.NewGuid(), "Demo", "demo@example.invalid", "Un trenino", DateTimeOffset.UtcNow);
        await using var scope = provider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRepository>();
        await repository.SaveAsync((Muflone.IAggregate)letter, Guid.NewGuid(), CancellationToken.None);
        var context = scope.ServiceProvider.GetRequiredService<EventStoreContext>();
        Assert.Single(await context.Set<EventStore>().Where(row => row.AggregateId == letter.LetterId.Value)
            .ToListAsync());
        await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlAsync(
            $"UPDATE dbo.EventStore SET Version = Version + 1 WHERE AggregateId = {letter.LetterId.Value}"));
    }

    [DedicatedMufloneNoDdlFact]
    public async Task Package_bootstrap_fails_when_schema_creation_is_not_permitted()
    {
        var connectionString = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL_NO_DDL")!;
        var sql = new SqlConnectionStringBuilder(connectionString);
        Assert.StartsWith("children_demo_test_", sql.InitialCatalog, StringComparison.Ordinal);
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] = connectionString,
            ["Muflone:EventHub:EventHubConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["Muflone:EventHub:EventHubName"] = "children-domain-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "children-analysis",
            ["Muflone:EventHub:BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["Muflone:EventHub:BlobStorageContainerName"] = "children-domain-checkpoints"
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddChildrenPersistence(configuration);
        var initializerType = services.Single(descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType?.Name == "EventStoreSchemaInitializerHostedService")
            .ImplementationType!;
        await using var provider = services.BuildServiceProvider();
        var initializer = (IHostedService)ActivatorUtilities.CreateInstance(provider, initializerType);

        await Assert.ThrowsAsync<SqlException>(() => initializer.StartAsync(CancellationToken.None));
    }

    [DedicatedMufloneListenerFact]
    public async Task Package_listener_starts_and_dispatches_a_synthetic_CES_envelope()
    {
        var connectionString = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL")!;
        var eventHubConnection = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_EVENTHUB")!;
        var blobConnection = Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_BLOB")!;
        Assert.StartsWith("children_demo_test_",
            new SqlConnectionStringBuilder(connectionString).InitialCatalog, StringComparison.Ordinal);
        var checkpointContainer = new BlobContainerClient(blobConnection, "children-domain-checkpoints");
        await checkpointContainer.CreateIfNotExistsAsync();

        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Muflone:SqlStore:ConnectionString"] = connectionString,
            ["Muflone:EventHub:EventHubConnectionString"] = eventHubConnection,
            ["Muflone:EventHub:EventHubName"] = "children-domain-events",
            ["Muflone:EventHub:EventHubConsumerGroup"] = "children-analysis",
            ["Muflone:EventHub:BlobStorageConnectionString"] = blobConnection,
            ["Muflone:EventHub:BlobStorageContainerName"] = "children-domain-checkpoints"
        });
        var received = new RecordingEventBus();
        using var host = new HostBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureServices(services =>
            {
                services.AddChildrenPersistence(configuration);
                services.AddSingleton<IEventBus>(received);
            })
            .Build();
        await host.StartAsync();
        try
        {
            var letter = Letter.Register(new LetterId(Guid.NewGuid().ToString("D")), Guid.NewGuid(),
                Guid.NewGuid(), "Demo", "demo@example.invalid", "Un trenino", DateTimeOffset.UtcNow);
            await using var scope = host.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IRepository>()
                .SaveAsync((IAggregate)letter, Guid.NewGuid(), CancellationToken.None);
            var context = scope.ServiceProvider.GetRequiredService<EventStoreContext>();
            var readiness = await new ChildrenDatabaseHealthCheck(context)
                .CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
            Assert.Equal(HealthStatus.Healthy, readiness.Status);
            var row = await context.Set<EventStore>().SingleAsync(item => item.AggregateId == letter.LetterId.Value);
            var data = JsonSerializer.Serialize(new
            {
                eventsource = new { cols = new[] { new { name = "Data" }, new { name = "Metadata" } } },
                eventrow = new
                {
                    current = JsonSerializer.Serialize(new
                    {
                        Data = Convert.ToHexString(row.Data),
                        Metadata = Convert.ToHexString(row.Metadata)
                    })
                }
            });
            var envelope = JsonSerializer.Serialize(new { data });
            await using var producer = new EventHubProducerClient(eventHubConnection, "children-domain-events");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
            while (!received.Event.Task.IsCompleted)
            {
                using var batch = await producer.CreateBatchAsync(timeout.Token);
                Assert.True(batch.TryAdd(new Azure.Messaging.EventHubs.EventData(envelope)));
                await producer.SendAsync(batch, timeout.Token);
                await Task.WhenAny(received.Event.Task, Task.Delay(TimeSpan.FromSeconds(2), timeout.Token));
                timeout.Token.ThrowIfCancellationRequested();
            }

            var registered = Assert.IsType<LetterRegistered>(await received.Event.Task);
            Assert.Equal(letter.LetterId.Value, registered.LetterId.Value);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    private sealed class RecordingEventBus : IEventBus
    {
        public TaskCompletionSource<IEvent> Event { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PublishAsync<T>(T message, CancellationToken cancellationToken) where T : class, IEvent
        {
            Event.TrySetResult(message);
            return Task.CompletedTask;
        }
    }

    private sealed class ExistingMufloneStoreFactAttribute : FactAttribute
    {
        public ExistingMufloneStoreFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("CHILDREN_TEST_APPEND_SYNTHETIC_EVENT")
                    != "I_CONFIRM_THE_DATABASE_IS_DEDICATED_AND_ONE_SYNTHETIC_EVENT_WILL_BE_PERSISTED"
                || new[]
                {
                    "CHILDREN_TEST_MUFLONE_SQL", "CHILDREN_TEST_MUFLONE_EVENTHUB",
                    "CHILDREN_TEST_MUFLONE_EVENTHUB_NAME", "CHILDREN_TEST_MUFLONE_CONSUMER_GROUP",
                    "CHILDREN_TEST_MUFLONE_BLOB", "CHILDREN_TEST_MUFLONE_CONTAINER"
                }.Any(name => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))))
            {
                Skip = "Requires an explicitly dedicated database, consent to append a synthetic event, and complete Muflone configuration.";
            }
        }
    }

    private sealed class DedicatedMufloneSqlFactAttribute : FactAttribute
    {
        public DedicatedMufloneSqlFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL"))
                || Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL_OWNERSHIP") != "isolated-demo")
            {
                Skip = "Requires an explicitly owned, isolated Children demo SQL database.";
            }
        }
    }

    private sealed class DedicatedMufloneNoDdlFactAttribute : FactAttribute
    {
        public DedicatedMufloneNoDdlFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL_NO_DDL"))
                || Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL_OWNERSHIP") != "isolated-demo")
            {
                Skip = "Requires an explicitly owned, isolated Children demo SQL database without DDL permissions.";
            }
        }
    }

    private sealed class DedicatedMufloneListenerFactAttribute : FactAttribute
    {
        public DedicatedMufloneListenerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL"))
                || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_EVENTHUB"))
                || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_BLOB"))
                || Environment.GetEnvironmentVariable("CHILDREN_TEST_MUFLONE_SQL_OWNERSHIP") != "isolated-demo")
            {
                Skip = "Requires explicitly owned SQL, Event Hubs and checkpoint resources for the isolated demo.";
            }
        }
    }

    private sealed class UnrelatedHostedService : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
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
}
