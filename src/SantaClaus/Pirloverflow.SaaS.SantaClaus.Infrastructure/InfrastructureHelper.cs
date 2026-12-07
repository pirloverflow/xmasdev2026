using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.SantaClaus.Application.Intake;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Configuration;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Messaging;
using Pirloverflow.SaaS.SantaClaus.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure;

public static class InfrastructureHelper
{
    public static IServiceCollection AddSantaClausInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<SantaClausOptions>, SantaClausOptionsValidator>();
        services.AddOptions<SantaClausOptions>()
            .Bind(configuration.GetSection(SantaClausOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);

        var connectionString = configuration.GetConnectionString("SqlServer");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The SqlServer connection string is required.");
        }

        services.AddDbContextFactory<SantaClausDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("SantaClausEfMigrationsHistory", "dbo")
                .MigrationsAssembly("Pirloverflow.SaaS.Migrations")));

        services.AddSingleton<ChildrenCloudEventReader>();
        services.AddScoped<IIntakeStore, LetterCaseStore>();
        services.AddScoped<ReceiveLetterHandler>();
        var intakeTransport = configuration["SantaClaus:Intake:Transport"] ?? "EventHubs";
        if (intakeTransport == "ServiceBus")
        {
            services.AddSingleton<ChildrenServiceBusHandler>();
            services.AddSingleton<ChildrenServiceBusReceiver>();
            services.AddSingleton<IChildrenIntakeStatus>(provider => provider.GetRequiredService<ChildrenServiceBusReceiver>());
            services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<ChildrenServiceBusReceiver>());
        }
        else if (intakeTransport == "EventHubs")
        {
            services.AddSingleton<ChildrenLetterReceiver>();
            services.AddSingleton<IChildrenIntakeStatus>(provider => provider.GetRequiredService<ChildrenLetterReceiver>());
            services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<ChildrenLetterReceiver>());
        }
        else if (intakeTransport != "MufloneServiceBus")
        {
            throw new InvalidOperationException($"Unsupported SantaClaus intake transport '{intakeTransport}'.");
        }

        return services;
    }
}
