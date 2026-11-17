using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure;

public sealed class SantaClausDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SantaClausDbContext>
{
    public SantaClausDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__SqlServer");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ConnectionStrings__SqlServer to a SQL Server 2025 design-time connection string.");
        }

        var options = new DbContextOptionsBuilder<SantaClausDbContext>()
            .UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("SantaClausEfMigrationsHistory", "dbo")
                .MigrationsAssembly("Pirloverflow.SaaS.Migrations"))
            .Options;
        return new SantaClausDbContext(options);
    }
}
