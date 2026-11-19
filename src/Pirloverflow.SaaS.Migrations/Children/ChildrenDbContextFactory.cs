using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure;

namespace Pirloverflow.SaaS.Migrations.Children;

public sealed class ChildrenDbContextFactory : IDesignTimeDbContextFactory<ChildrenDbContext>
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

        var options = new DbContextOptionsBuilder<ChildrenDbContext>()
            .UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("__EFMigrationsHistory_Children", "dbo")
                .MigrationsAssembly("Pirloverflow.SaaS.Migrations"))
            .Options;
        return new ChildrenDbContext(options);
    }
}
