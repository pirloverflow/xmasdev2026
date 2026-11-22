using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.Children.Infrastructure;

public static class InfrastructureHelper
{
    public static IServiceCollection AddChildrenInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<ChildrenOptions>, ChildrenOptionsValidator>();
        services.AddSingleton<IValidateOptions<ChildrenOptions>, ChildrenEventHubsConnectionValidator>();
        services.AddOptions<ChildrenOptions>()
            .Bind(configuration.GetSection(ChildrenOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);

        var connectionString = configuration.GetConnectionString("SqlServer");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The SqlServer connection string is required.");
        }

        services.AddDbContextFactory<ChildrenDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("ChildrenEfMigrationsHistory", "dbo")
                .MigrationsAssembly("Pirloverflow.SaaS.Migrations")));
        services.AddSingleton<IIntegrationEventSerializer, ChildrenIntegrationEventSerializer>();
        services.AddSingleton<IEventHubsCapacityProbe, EventHubsCapacityProbe>();
        services.AddScoped<ISubmissionV2Store, ChildrenSubmissionV2Store>();
        services.AddScoped<SubmitLetterV2Handler>();
        services.AddHostedService<ChildrenEventHubsDispatcher>();
        services.AddHostedService<ChildrenReplayCoordinator>();
        services.AddScoped<ChildrenCesReadiness>();

        return services;
    }
}
