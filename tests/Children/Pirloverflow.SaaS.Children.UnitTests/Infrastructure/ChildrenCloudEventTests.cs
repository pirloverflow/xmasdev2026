using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging.Abstractions;
using Muflone.Messages;
using Muflone.Messages.Events;
using Muflone.Persistence;
using Muflone.Transport.Azure.Factories;
using Muflone.Transport.Azure.Models;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class ChildrenCloudEventTests
{
    [Fact]
    public void Cloud_event_uses_fact_identity_and_stable_distinct_wish_ids()
    {
        var fact = new LetterRegistered(Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
            "Ada", "ada@example.test", "due libri e un treno", DateTimeOffset.UtcNow, 1);
        var wishes = new[] { new AnalyzedWish("due libri", "due"), new AnalyzedWish("un treno", "un") };

        var bytes = ChildrenCloudEvent.Serialize(fact, wishes);
        using var root = JsonDocument.Parse(bytes);
        var cloudEvent = root.RootElement;
        var data = cloudEvent.GetProperty("data");
        var items = data.GetProperty("wishes");
        Assert.Equal(fact.MessageId, cloudEvent.GetProperty("id").GetGuid());
        Assert.Equal("children.letter-submitted.v3", cloudEvent.GetProperty("type").GetString());
        Assert.Equal(fact.SubmittedAtUtc, cloudEvent.GetProperty("time").GetDateTimeOffset());
        Assert.Equal(fact.RequestId, cloudEvent.GetProperty("causationid").GetGuid());
        Assert.Equal(Guid.Parse(fact.LetterId.Value), cloudEvent.GetProperty("correlationid").GetGuid());
        Assert.Equal(fact.OriginalText, data.GetProperty("originalText").GetString());
        Assert.Equal(1, items[0].GetProperty("ordinal").GetInt32());
        Assert.Equal(2, items[1].GetProperty("ordinal").GetInt32());
        Assert.NotEqual(items[0].GetProperty("wishId").GetGuid(), items[1].GetProperty("wishId").GetGuid());
        Assert.Equal(bytes, ChildrenCloudEvent.Serialize(fact, wishes));
    }

    [Fact]
    public void Version_five_identifier_matches_rfc_example()
    {
        var dnsNamespace = Guid.Parse("6ba7b810-9dad-11d1-80b4-00c04fd430c8");
        Assert.Equal(Guid.Parse("2ed6657d-e927-568b-95e1-2665a8aea6a2"),
            ChildrenCloudEvent.CreateVersionFiveId(dnsNamespace, "www.example.com"));
    }

    [Fact]
    public async Task Publisher_uses_muflone_transport_and_roundtrips_integration_event()
    {
        var fact = new LetterRegistered(Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
            "Ada", "ada@example.test", "un libro", DateTimeOffset.UtcNow, 1);
        var sender = new RecordingSender();
        var factory = new RecordingSenderFactory(sender);
        var eventBus = new Muflone.Transport.Azure.ServiceBus(factory,
            NullLogger<Muflone.Transport.Azure.ServiceBus>.Instance);
        var publisher = new ServiceBusAnalyzedLetterPublisher(eventBus, 200 * 1024);

        await publisher.PublishAsync(fact, [new AnalyzedWish("un libro", "un")], CancellationToken.None);

        var message = Assert.IsType<ServiceBusMessage>(sender.Message);
        Assert.Equal(fact.MessageId.ToString("D"), message.MessageId);
        Assert.Equal(typeof(ChildrenLetterSubmittedIntegrationEvent), factory.MessageType);
        Assert.NotNull(typeof(IntegrationEventHandlerAsync<>).MakeGenericType(typeof(ChildrenLetterSubmittedIntegrationEvent)));
        Assert.Equal(typeof(ChildrenLetterSubmittedIntegrationEvent).FullName, message.ApplicationProperties["EventName"]);
        var received = await new Serializer().DeserializeAsync<ChildrenLetterSubmittedIntegrationEvent>(
            message.Body.ToString());
        Assert.NotNull(received);
        Assert.Equal(fact.MessageId, received.MessageId);
        Assert.Equal(3, received.Version);
        Assert.Equal(fact.RequestId, received.Headers.CorrelationId);
        Assert.Equal(fact.LetterId.Value, received.AggregateId.Value);
        Assert.Equal(fact.SubmittedAtUtc, received.OccurredAtUtc);
        Assert.Equal(fact.RequestId, received.Data.RequestId);
        Assert.Equal(fact.OriginalText, received.Data.OriginalText);
        Assert.Equal("un libro", Assert.Single(received.Data.Wishes).OriginalText);
    }

    [Fact]
    public async Task Default_muflone_factory_routes_to_event_type_name()
    {
        await using var client = new ServiceBusClient(
            "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==");
        await using var factory = new ServiceBusSenderFactory(client,
            new AzureServiceBusConfiguration("unused", "", "children"));
        var fact = new LetterRegistered(Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
            "Ada", "ada@example.test", "un libro", DateTimeOffset.UtcNow, 1);
        var message = new ChildrenLetterSubmittedIntegrationEvent(fact.MessageId, fact.SubmittedAtUtc,
            ChildrenCloudEvent.CreateRegistration(fact, [new AnalyzedWish("un libro", "un")]));

        Assert.Equal(nameof(ChildrenLetterSubmittedIntegrationEvent), factory.Create(message).EntityPath);
    }

    [Fact]
    public async Task Publisher_rejects_oversized_message_without_sending()
    {
        var fact = new LetterRegistered(Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
            "Ada", "ada@example.test", "un libro", DateTimeOffset.UtcNow, 1);
        var sender = new RecordingSender();
        var eventBus = new Muflone.Transport.Azure.ServiceBus(new RecordingSenderFactory(sender),
            NullLogger<Muflone.Transport.Azure.ServiceBus>.Instance);
        var publisher = new ServiceBusAnalyzedLetterPublisher(eventBus, 10);

        await Assert.ThrowsAsync<IntegrationPayloadTooLargeException>(() =>
            publisher.PublishAsync(fact, [new AnalyzedWish("un libro", "un")], CancellationToken.None));
        Assert.Null(sender.Message);
    }

    private sealed class RecordingSenderFactory(RecordingSender sender) : IServiceBusSenderFactory
    {
        public Type? MessageType { get; private set; }

        public ServiceBusSender Create<T>(T message) where T : IMessage
        {
            MessageType = message.GetType();
            return sender;
        }
    }

    private sealed class RecordingSender : ServiceBusSender
    {
        public ServiceBusMessage? Message { get; private set; }
        public override string FullyQualifiedNamespace => "example.servicebus.windows.net";
        public override string EntityPath => nameof(ChildrenLetterSubmittedIntegrationEvent);

        public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default)
        {
            Message = message;
            return Task.CompletedTask;
        }
    }
}
