using Microsoft.EntityFrameworkCore.Design;
using Pirloverflow.SaaS.SantaClaus.Infrastructure;

namespace Pirloverflow.SaaS.Migrations.DesignTime;

public sealed class SantaClausMigrationContextFactory : IDesignTimeDbContextFactory<SantaClausDbContext>
{
    public SantaClausDbContext CreateDbContext(string[] args) =>
        new SantaClausDesignTimeDbContextFactory().CreateDbContext(args);
}
