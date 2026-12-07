using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Muflone.Persistence;
using Muflone.Transport.Azure.Models;
using Newtonsoft.Json.Linq;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;
using Pirloverflow.SaaS.SantaClaus.Infrastructure;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;
using Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

namespace Pirloverflow.SaaS.SantaClaus.ContractTests;

public sealed class MufloneIntakeContractTests
{
    [Fact]
    public void Infrastructure_registers_one_muflone_subscriber_and_webapi_registers_one_handler()
    {
        var configuration = CreateConfiguration(
            ("SantaClaus:Intake:Transport", "MufloneServiceBus"),
            ("Muflone:ServiceBus:Enabled", "true"),
            ("Muflone:ServiceBus:ConnectionString",
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA=="),
            ("Muflone:ServiceBus:ClientId", "santaclaus"));
        var services = new ServiceCollection();

        services.AddSantaClausInfrastructure(configuration);
        services.AddChildrenLetterSubmittedIntegrationEvent(configuration);

        var transportAssembly = typeof(AzureServiceBusConfiguration).Assembly;
        var transportHostedServices = services
            .Where(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType?.Assembly == transportAssembly)
            .ToArray();
        var eventHandlers = services
            .Where(descriptor =>
                descriptor.ImplementationType == typeof(ChildrenLetterSubmittedIntegrationEventHandler))
            .ToArray();

        Assert.Single(transportHostedServices);
        Assert.Single(eventHandlers);
        Assert.DoesNotContain(
            services,
            descriptor => descriptor.ServiceType == typeof(ChildrenLetterReceiver)
                || descriptor.ServiceType == typeof(ChildrenServiceBusReceiver));
    }

    [Theory]
    [InlineData("Muflone:ServiceBus:Enabled", "false")]
    [InlineData("Muflone:ServiceBus:ConnectionString", null)]
    [InlineData("Muflone:ServiceBus:ConnectionString", "")]
    [InlineData("Muflone:ServiceBus:ConnectionString", "   ")]
    [InlineData("Muflone:ServiceBus:ClientId", null)]
    [InlineData("Muflone:ServiceBus:ClientId", "")]
    [InlineData("Muflone:ServiceBus:ClientId", "   ")]
    public void Selected_muflone_route_rejects_invalid_settings_before_transport_registration(
        string invalidKey,
        string? invalidValue)
    {
        var values = new Dictionary<string, string?>
        {
            ["SantaClaus:Intake:Transport"] = "MufloneServiceBus",
            ["Muflone:ServiceBus:Enabled"] = "true",
            ["Muflone:ServiceBus:ConnectionString"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=not-a-secret",
            ["Muflone:ServiceBus:ClientId"] = "santaclaus"
        };
        values[invalidKey] = invalidValue;
        values["ConnectionStrings:SqlServer"] = "Server=(local);Database=test;";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddSantaClausInfrastructure(configuration));

        Assert.Contains(invalidKey, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("not-a-secret", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(
            services,
            descriptor => descriptor.ImplementationType?.Assembly == typeof(AzureServiceBusConfiguration).Assembly);
        Assert.DoesNotContain(
            services,
            descriptor => descriptor.ServiceType == typeof(ChildrenLetterReceiver)
                || descriptor.ServiceType == typeof(ChildrenServiceBusReceiver));
    }

    [Theory]
    [InlineData("EventHubs")]
    [InlineData("ServiceBus")]
    public void Legacy_routes_do_not_register_muflone_transport(string transport)
    {
        var values = new Dictionary<string, string?>
        {
            ["SantaClaus:Intake:Transport"] = transport,
            ["ConnectionStrings:ChildrenIntakeServiceBus"] = "Endpoint=sb://legacy.example.invalid/;",
            ["ConnectionStrings:SqlServer"] = "Server=(local);Database=test;"
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();

        services.AddSantaClausInfrastructure(configuration);
        services.AddChildrenLetterSubmittedIntegrationEvent(configuration);

        var legacyReceiver = transport == "EventHubs"
            ? typeof(ChildrenLetterReceiver)
            : typeof(ChildrenServiceBusReceiver);

        Assert.Contains(services, descriptor => descriptor.ServiceType == legacyReceiver);
        Assert.DoesNotContain(
            services,
            descriptor => descriptor.ImplementationType?.Assembly == typeof(AzureServiceBusConfiguration).Assembly);
    }

    [Fact]
    public async Task Fixed_type_serializer_reads_the_publisher_wire_without_activating_type_metadata()
    {
        var source = CreateEvent();
        var wire = await new Serializer().SerializeAsync(source);
        var envelope = JObject.Parse(wire);
        envelope["$type"] = "System.IO.FileInfo, System.Private.CoreLib";

        var result = await new ChildrenMufloneEventSerializer()
            .DeserializeAsync<ChildrenLetterSubmittedIntegrationEvent>(envelope.ToString());

        Assert.NotNull(result);
        Assert.Equal(source.MessageId, result.MessageId);
        Assert.Equal(source.Data.LetterId, result.Data.LetterId);
        Assert.Equal(source.Data.RequestId, result.Data.RequestId);
        Assert.Equal(source.Data.ChildEmail, result.Data.ChildEmail);
        Assert.Equal(
            source.Data.Wishes.Select(wish => wish.WishId),
            result.Data.Wishes.Select(wish => wish.WishId));
        Assert.Equal(source.AggregateId.Value, result.AggregateId.Value);
        Assert.IsType<ChildrenLetterIntegrationId>(result.AggregateId);
    }

    [Fact]
    public async Task Handler_preserves_v3_receipt_fields_and_orders_wishes()
    {
        var store = new RecordingStore();
        var handler = CreateHandler(store);
        var @event = CreateEvent();

        await handler.HandleAsync(@event);

        Assert.NotNull(store.Registration);
        Assert.Equal(@event.MessageId, store.Registration.EventId);
        Assert.Equal(@event.Data.LetterId, store.Registration.LetterId);
        Assert.Equal(3, store.Registration.RegistrationVersion);
        Assert.Equal(ChildrenLetterSubmittedV3.EventType, store.Registration.EventType);
        Assert.Equal("MufloneServiceBus", store.Registration.Transport);
        Assert.Equal(
            @event.Data.Wishes.OrderBy(wish => wish.Ordinal).Select(wish => wish.WishId),
            store.Registration.Wishes.Select(wish => wish.WishId));
        Assert.Equal(
            @event.Data.Wishes.Single(wish => wish.Ordinal == 1).OriginalQuantityText,
            store.Registration.Wishes[0].OriginalQuantityText);
        Assert.Equal(64, store.Registration.RegistrationHash.Length);
        Assert.Equal(64, store.Registration.PayloadHash.Length);
        Assert.Null(store.Registration.Namespace);
        Assert.Null(store.Registration.SequenceNumber);
    }

    [Fact]
    public async Task Handler_rejects_inconsistent_muflone_identity_before_receipt_write()
    {
        var store = new RecordingStore();
        var @event = CreateEvent();
        @event.Headers.CorrelationId = Guid.NewGuid();

        var exception = await Assert.ThrowsAsync<InvalidDataException>(
            () => CreateHandler(store).HandleAsync(@event));

        Assert.Equal("invalid_event_identity", exception.Message);
        Assert.Null(store.Registration);
    }

    [Fact]
    public async Task Handler_treats_an_unchanged_replay_as_success()
    {
        var store = new RecordingStore { Result = IntakeReceiptResult.Duplicate };

        await CreateHandler(store).HandleAsync(CreateEvent());

        Assert.NotNull(store.Registration);
    }

    [Fact]
    public async Task Handler_surfaces_conflicts_as_safe_failures()
    {
        var store = new RecordingStore { Result = IntakeReceiptResult.Conflict };

        var exception = await Assert.ThrowsAsync<InvalidDataException>(
            () => CreateHandler(store).HandleAsync(CreateEvent()));

        Assert.Equal("registration_conflict", exception.Message);
    }

    [Fact]
    public async Task Handler_returns_only_sanitized_errors_for_intake_failures()
    {
        var store = new RecordingStore { Failure = new InvalidOperationException("child email must not be logged") };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateHandler(store).HandleAsync(CreateEvent()));

        Assert.Equal("intake_processing_failed", exception.Message);
    }

    private static ChildrenLetterSubmittedIntegrationEventHandler CreateHandler(RecordingStore store) =>
        new(NullLoggerFactory.Instance, new ReceiveLetterHandler(store), TimeProvider.System);

    private static ChildrenLetterSubmittedIntegrationEvent CreateEvent()
    {
        var letterId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var occurredAtUtc = DateTimeOffset.UtcNow;
        var data = new ChildrenRegistrationV3(
            letterId,
            requestId,
            Guid.NewGuid(),
            "Ada",
            "ada@example.test",
            "A letter",
            [
                new RegisteredWishV2(Guid.NewGuid(), 2, "A book", null),
                new RegisteredWishV2(Guid.NewGuid(), 1, "A toy", "one")
            ]);
        return new ChildrenLetterSubmittedIntegrationEvent(eventId, occurredAtUtc, data);
    }

    private static IConfiguration CreateConfiguration(params (string Key, string Value)[] values)
    {
        var configurationValues = values
            .Append((Key: "ConnectionStrings:SqlServer", Value: "Server=(local);Database=test;"))
            .ToDictionary(value => value.Key, value => (string?)value.Value);
        return new ConfigurationBuilder().AddInMemoryCollection(configurationValues).Build();
    }

    private sealed class RecordingStore : IIntakeStore
    {
        public ReceivedRegistration? Registration { get; private set; }

        public Exception? Failure { get; init; }

        public IntakeReceiptResult Result { get; init; } = IntakeReceiptResult.Received;

        public Task<IntakeReceiptResult> ReceiveAsync(
            ReceivedRegistration registration,
            CancellationToken cancellationToken)
        {
            Registration = registration;
            if (Failure is not null)
            {
                throw Failure;
            }

            return Task.FromResult(Result);
        }

        public Task RecordQuarantineAsync(QuarantineObservation observation, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
