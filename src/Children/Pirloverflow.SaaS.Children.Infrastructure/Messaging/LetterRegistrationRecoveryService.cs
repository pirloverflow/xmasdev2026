using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.RegisterLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class LetterRegistrationRecoveryService(
    IServiceScopeFactory scopeFactory,
    ChildrenDomainEventBus eventBus,
    LetterRegistrationRecoveryHealth recoveryHealth,
    IOptions<ChildrenAnalysisOptions> options,
    ILogger<LetterRegistrationRecoveryService> logger) : BackgroundService
{
    private readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunSweepAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                recoveryHealth.MarkDegraded(exception.GetType().Name);
                logger.LogError(
                    "Children registration recovery sweep failed with {ErrorType}; retrying.",
                    exception.GetType().Name);
                await Task.Delay(_retryDelay, stoppingToken);
                continue;
            }

            await eventBus.WaitForSignalAsync(
                TimeSpan.FromSeconds(options.Value.RegistrationRecoveryIdleDelaySeconds),
                stoppingToken);
        }
    }

    public async Task RunSweepAsync(CancellationToken cancellationToken)
    {
        using var readScope = scopeFactory.CreateScope();
        var reader = readScope.ServiceProvider.GetRequiredService<MufloneLetterEventReader>();
        var highWaterMark = await reader.GetHighWaterMarkAsync(cancellationToken);
        var afterPosition = 0L;
        var hadFactFailures = false;

        while (afterPosition < highWaterMark)
        {
            var registrations = await reader.ReadUnhandedRegistrationsAsync(
                afterPosition,
                highWaterMark,
                options.Value.RegistrationRecoveryBatchSize,
                cancellationToken);
            if (registrations.Count == 0)
            {
                break;
            }

            foreach (var registration in registrations)
            {
                try
                {
                    using var handlerScope = scopeFactory.CreateScope();
                    var handler = handlerScope.ServiceProvider.GetRequiredService<LetterRegisteredHandler>();
                    await handler.HandleAsync(registration.Event, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    hadFactFailures = true;
                    recoveryHealth.MarkDegraded(exception.GetType().Name);
                    logger.LogError(
                        "Children registration {DomainEventId} handoff failed with {ErrorType}; later facts will continue.",
                        registration.Event.MessageId,
                        exception.GetType().Name);
                }

                afterPosition = registration.CommitPosition;
            }
        }

        if (!hadFactFailures)
        {
            recoveryHealth.MarkHealthy();
        }
    }
}
