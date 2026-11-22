using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Migrations.Children;

namespace Pirloverflow.SaaS.Migrations.DesignTime;

public sealed class ChildrenMigrationContextFactory : IDesignTimeDbContextFactory<ChildrenDbContext>
{
    public ChildrenDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();
        var connectionString = configuration.GetConnectionString("SqlServer");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The SqlServer connection string is required.");
        }

        var interceptor = new CesMigrationConnectionInterceptor(
            configuration["CES_MASTER_KEY_PASSWORD"],
            configuration["CES_EVENT_HUB_NAMESPACE"]);
        var options = new DbContextOptionsBuilder<ChildrenDbContext>()
            .UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("ChildrenEfMigrationsHistory", "dbo")
                .MigrationsAssembly("Pirloverflow.SaaS.Migrations"))
            .AddInterceptors(interceptor)
            .Options;
        return new ChildrenDbContext(options);
    }
}
