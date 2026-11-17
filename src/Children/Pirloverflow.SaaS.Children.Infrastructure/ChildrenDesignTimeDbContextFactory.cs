using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Pirloverflow.SaaS.Children.Infrastructure;

public sealed class ChildrenDesignTimeDbContextFactory : IDesignTimeDbContextFactory<ChildrenDbContext>
{
    public ChildrenDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__SqlServer");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ConnectionStrings__SqlServer to a SQL Server 2025 design-time connection string.");
        }

        var options = new DbContextOptionsBuilder<ChildrenDbContext>()
            .UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("ChildrenEfMigrationsHistory", "dbo")
                .MigrationsAssembly("Pirloverflow.SaaS.Migrations"))
            .Options;
        return new ChildrenDbContext(options);
    }
}
