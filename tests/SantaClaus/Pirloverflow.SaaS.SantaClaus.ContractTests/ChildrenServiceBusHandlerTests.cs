using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;
using Pirloverflow.SaaS.SantaClaus.Infrastructure;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.SantaClaus.ContractTests;

public sealed class ChildrenServiceBusHandlerTests
{
    [Theory]
    [InlineData(IntakeReceiptResult.Received)]
    [InlineData(IntakeReceiptResult.Duplicate)]
    public async Task Completes_only_after_inbox_store_returns(IntakeReceiptResult result)
    {
        var store = new RecordingStore { Result = result, Gate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        await using var provider = CreateProvider(store);
        var receiver = new RecordingReceiver();
        var handler = CreateHandler(provider);
        var operation = handler.HandleAsync(CreateArgs(receiver));
        try
        {
            await store.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(receiver.Completed);
        }
        finally
        {
            store.Gate.SetResult();
        }

        await operation;
        Assert.True(receiver.Completed);
        Assert.Null(receiver.DeadLetterReason);
        Assert.NotNull(store.Registration);
    }

    [Fact]
    public async Task Conflict_is_dead_lettered_without_completion()
    {
        var store = new RecordingStore { Result = IntakeReceiptResult.Conflict };
        await using var provider = CreateProvider(store);
        var receiver = new RecordingReceiver();

        await CreateHandler(provider).HandleAsync(CreateArgs(receiver));

        Assert.False(receiver.Completed);
        Assert.Equal("registration_conflict", receiver.DeadLetterReason);
    }

    [Fact]
    public async Task Invalid_message_is_dead_lettered_before_store()
    {
        var store = new RecordingStore();
        await using var provider = CreateProvider(store);
        var receiver = new RecordingReceiver();
        var args = CreateArgs(receiver, invalidMessageId: true);

        await CreateHandler(provider).HandleAsync(args);

        Assert.False(receiver.Completed);
        Assert.Equal("invalid_message_id", receiver.DeadLetterReason);
        Assert.Null(store.Registration);
    }

    [Fact]
    public async Task Store_failure_does_not_settle_message()
    {
        var store = new RecordingStore { Fail = true };
        await using var provider = CreateProvider(store);
        var receiver = new RecordingReceiver();

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateHandler(provider).HandleAsync(CreateArgs(receiver)));
        Assert.False(receiver.Completed);
        Assert.Null(receiver.DeadLetterReason);
    }

    [Fact]
    public async Task Service_bus_mode_registers_only_its_own_intake_receiver()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:SqlServer"] = "Server=localhost;Database=Santa;Integrated Security=true",
            ["ConnectionStrings:ChildrenIntakeServiceBus"] =
                "Endpoint=sb://example.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==",
            ["SantaClaus:Intake:Transport"] = "ServiceBus"
        });
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSantaClausInfrastructure(configuration);
        await using var provider = services.BuildServiceProvider();

        Assert.IsType<ChildrenServiceBusReceiver>(provider.GetRequiredService<IChildrenIntakeStatus>());
        Assert.Contains(provider.GetServices<IHostedService>(), service => service is ChildrenServiceBusReceiver);
        Assert.DoesNotContain(provider.GetServices<IHostedService>(), service => service is ChildrenLetterReceiver);
    }

    [Fact]
    public void Service_bus_mode_requires_its_own_connection()
    {
        var config = new ConfigurationManager();
        config["ConnectionStrings:SqlServer"] = "Server=localhost;Database=Santa";
        var options = new SantaClausOptions
        {
            UseLocalTransports = true,
            AiDeployment = "test",
            Intake = new() { Transport = "ServiceBus" }
        };

        var result = new SantaClausOptionsValidator(config).Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, failure => failure.Contains("ChildrenIntakeServiceBus", StringComparison.Ordinal));
    }

    private static ServiceProvider CreateProvider(RecordingStore store) => new ServiceCollection()
        .AddSingleton<IIntakeStore>(store)
        .AddScoped<ReceiveLetterHandler>()
        .BuildServiceProvider();

    private static ChildrenServiceBusHandler CreateHandler(ServiceProvider provider) => new(
        new ChildrenCloudEventReader(), provider.GetRequiredService<IServiceScopeFactory>(),
        TimeProvider.System, NullLogger<ChildrenServiceBusHandler>.Instance);

    private static ProcessMessageEventArgs CreateArgs(RecordingReceiver receiver, bool invalidMessageId = false)
    {
        var fact = new LetterRegistered(Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
            "Ada", "ada@example.test", "un libro", DateTimeOffset.UtcNow, 1);
        var bytes = ChildrenCloudEvent.Serialize(fact, [new AnalyzedWish("un libro", "un")]);
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromBytes(bytes),
            messageId: invalidMessageId ? Guid.NewGuid().ToString("D") : fact.MessageId.ToString("D"),
            contentType: "application/cloudevents+json");
        return new ProcessMessageEventArgs(message, receiver, "test", CancellationToken.None);
    }

    private sealed class RecordingStore : IIntakeStore
    {
        public IntakeReceiptResult Result { get; set; }
        public bool Fail { get; set; }
        public TaskCompletionSource? Gate { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ReceivedRegistration? Registration { get; private set; }

        public async Task<IntakeReceiptResult> ReceiveAsync(ReceivedRegistration registration, CancellationToken cancellationToken)
        {
            Registration = registration;
            Started.TrySetResult();
            if (Gate is not null) await Gate.Task.WaitAsync(cancellationToken);
            if (Fail) throw new InvalidOperationException("Synthetic failure");
            return Result;
        }

        public Task RecordQuarantineAsync(QuarantineObservation observation, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingReceiver : ServiceBusReceiver
    {
        public override string FullyQualifiedNamespace => "example.servicebus.windows.net";
        public override string EntityPath => "children-letter-submitted";
        public bool Completed { get; private set; }
        public string? DeadLetterReason { get; private set; }

        public override Task CompleteMessageAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken = default)
        {
            Completed = true;
            return Task.CompletedTask;
        }

        public override Task DeadLetterMessageAsync(ServiceBusReceivedMessage message, string deadLetterReason,
            string? deadLetterErrorDescription = null, CancellationToken cancellationToken = default)
        {
            DeadLetterReason = deadLetterReason;
            return Task.CompletedTask;
        }
    }
}
