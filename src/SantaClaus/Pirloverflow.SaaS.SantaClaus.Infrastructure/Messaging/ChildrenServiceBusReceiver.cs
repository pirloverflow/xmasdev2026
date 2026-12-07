using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;

public sealed class ChildrenServiceBusReceiver(
    IConfiguration configuration,
    IOptions<SantaClausOptions> options,
    ChildrenServiceBusHandler handler,
    ILogger<ChildrenServiceBusReceiver> logger) : IHostedService, IAsyncDisposable, IChildrenIntakeStatus
{
    private ServiceBusClient? _client;
    private ServiceBusProcessor? _processor;
    private volatile bool _failed;

    public bool IsReady => _processor is { IsProcessing: true } && !_failed;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var connectionString = configuration.GetConnectionString("ChildrenIntakeServiceBus");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:ChildrenIntakeServiceBus is required.");
        }

        _client = new ServiceBusClient(connectionString);
        _processor = _client.CreateProcessor(options.Value.Intake.QueueName, new ServiceBusProcessorOptions
        {
            ReceiveMode = ServiceBusReceiveMode.PeekLock,
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 1
        });
        _processor.ProcessMessageAsync += ProcessMessageAsync;
        _processor.ProcessErrorAsync += ProcessErrorAsync;
        await _processor.StartProcessingAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_processor is not null)
        {
            _processor.ProcessMessageAsync -= ProcessMessageAsync;
            _processor.ProcessErrorAsync -= ProcessErrorAsync;
            await _processor.DisposeAsync();
        }

        if (_client is not null)
        {
            await _client.DisposeAsync();
        }
    }

    private async Task ProcessMessageAsync(ProcessMessageEventArgs args)
    {
        await handler.HandleAsync(args);
        _failed = false;
    }

    private Task ProcessErrorAsync(ProcessErrorEventArgs args)
    {
        _failed = true;
        logger.LogError("Children Service Bus intake failed during {Operation} with {FailureType}.",
            args.ErrorSource, args.Exception.GetType().Name);
        return Task.CompletedTask;
    }
}
