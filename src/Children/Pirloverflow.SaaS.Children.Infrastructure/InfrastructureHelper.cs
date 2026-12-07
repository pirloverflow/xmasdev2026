using Azure.Core;
using Azure.Identity;
using Azure.Messaging.EventHubs.Producer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Muflone;
using Muflone.Persistence.Sql;
using Muflone.Persistence.Sql.Dispatcher;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

namespace Pirloverflow.SaaS.Children.Infrastructure;

public static class InfrastructureHelper
{
    public static IServiceCollection AddChildrenPersistence(
        this IServiceCollection services,
        IConfigurationManager configuration)
    {
        RequiredSetting(configuration.GetSection("Muflone:SqlStore"), "ConnectionString");

        var eventHub = configuration.GetSection("Muflone:EventHub");
        RequiredSetting(eventHub, "EventHubConnectionString");
        RequiredSetting(eventHub, "EventHubName");
        RequiredSetting(eventHub, "EventHubConsumerGroup");
        RequiredSetting(eventHub, "BlobStorageConnectionString");
        RequiredSetting(eventHub, "BlobStorageContainerName");
        var eventHubParameters = eventHub.Get<EventHubParameters>()
            ?? throw new InvalidOperationException("Muflone:EventHub configuration is required.");
        services.AddSingleton(eventHubParameters);
        services.AddSingleton<ChildrenDomainEventBus>();
        services.AddSingleton<IEventBus>(provider =>
            provider.GetRequiredService<ChildrenDomainEventBus>());
        services.AddEventstoreSqlPersistence(configuration, ensureSchema: true);
        var dispatcher = services.Single(descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(EventDispatcherHostedService));
        services.Remove(dispatcher);
        return services;
    }

    private static void RequiredSetting(IConfigurationSection section, string name)
    {
        if (string.IsNullOrWhiteSpace(section[name]))
        {
            throw new InvalidOperationException($"{section.Path}:{name} is required.");
        }
    }

    public static IServiceCollection AddChildrenStreamingAdapter(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<ChildrenStreamingAdapterOptions>, ChildrenStreamingAdapterOptionsValidator>();
        services.AddOptions<ChildrenStreamingAdapterOptions>()
            .Bind(configuration.GetSection(ChildrenStreamingAdapterOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<ChildrenStreamingAdapterOptions>>().Value;
            return new EventHubProducerClient(
                options.TargetNamespace,
                options.TargetHub,
                provider.GetRequiredService<TokenCredential>());
        });
        services.AddSingleton<IApplicationEventForwarder, EventHubsApplicationEventForwarder>();
        services.AddHostedService<ChildrenStreamingAdapterService>();

        return services;
    }
}
