using Azure.Core;
using Azure.Identity;
using Azure.Messaging.EventHubs.Producer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Muflone;
using Muflone.Persistence;
using Muflone.Persistence.Sql;
using Muflone.Persistence.Sql.Persistence;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Application.RegisterLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Analysis;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;

namespace Pirloverflow.SaaS.Children.Infrastructure;

public static class InfrastructureHelper
{
    public static IServiceCollection AddChildrenPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<ChildrenOptions>(configuration.GetSection(ChildrenOptions.SectionName));

        var connectionString = configuration.GetConnectionString("SqlServer");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The SqlServer connection string is required.");
        }

        services.AddDbContextFactory<ChildrenDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("ChildrenEfMigrationsHistory", "dbo")
                .MigrationsAssembly("Pirloverflow.SaaS.Migrations")));
        services.AddScoped<EventStoreContext>(provider =>
            provider.GetRequiredService<ChildrenDbContext>());
        services.AddSingleton<ChildrenDomainEventBus>();
        services.AddSingleton<IEventBus>(provider =>
            provider.GetRequiredService<ChildrenDomainEventBus>());
        services.AddScoped<EventStoreRepository>();
        services.AddScoped<MufloneLetterEventReader>();
        services.AddScoped<IRepository, MufloneLetterRepository>();
        services.AddScoped<ILetterRegistrationLookup, EfLetterRegistrationLookup>();
        services.AddScoped<ILetterRegistrationReadiness, EfLetterRegistrationReadiness>();
        services.AddScoped<ILetterRegistrationProjection, EfLetterRegistrationProjection>();
        services.AddScoped<LetterRegisteredHandler>();
        services.AddSingleton<LetterRegistrationRecoveryHealth>();
        services.AddHostedService<LetterRegistrationRecoveryService>();
        services.AddSingleton<LetterDomainEventSerializer>();
        services.AddScoped<ChildrenCesReadiness>();

        return services;
    }

    public static IServiceCollection AddChildrenAnalysis(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<ChildrenAnalysisOptions>, ChildrenAnalysisOptionsValidator>();
        services.AddOptions<ChildrenAnalysisOptions>()
            .Bind(configuration.GetSection(ChildrenAnalysisOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
        if (configuration.GetValue<bool>("Children:Analysis:TestFake"))
        {
            services.AddSingleton<ILetterWishAnalyzer, DeterministicTestLetterWishAnalyzer>();
        }
        else
        {
            services.AddSingleton<ILetterWishAnalyzer, AgentFrameworkLetterWishAnalyzer>();
        }
        services.AddSingleton<IIntegrationEventSerializer, ChildrenIntegrationEventSerializer>();
        services.AddScoped<ILetterAnalysisWorkStore, EfLetterAnalysisWorkStore>();
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<ChildrenAnalysisOptions>>().Value;
            return new LetterAnalysisRetryPolicy(
                options.MaxAttemptsPerCycle,
                options.InitialBackoffSeconds,
                options.MaximumBackoffSeconds);
        });
        services.AddScoped<AnalyzeLetterHandler>();
        services.AddHostedService<LetterAnalysisProcessor>();

        return services;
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
