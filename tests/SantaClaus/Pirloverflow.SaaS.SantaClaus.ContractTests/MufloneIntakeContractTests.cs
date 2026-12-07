using Microsoft.Extensions.Logging.Abstractions;
using Muflone.Persistence;
using Newtonsoft.Json.Linq;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;
using Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

namespace Pirloverflow.SaaS.SantaClaus.ContractTests;

public sealed class MufloneIntakeContractTests
{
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
