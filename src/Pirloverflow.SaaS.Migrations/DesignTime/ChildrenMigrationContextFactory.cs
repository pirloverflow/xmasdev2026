using Microsoft.EntityFrameworkCore.Design;
using Pirloverflow.SaaS.Children.Infrastructure;

namespace Pirloverflow.SaaS.Migrations.DesignTime;

public sealed class ChildrenMigrationContextFactory : IDesignTimeDbContextFactory<ChildrenDbContext>
{
    public ChildrenDbContext CreateDbContext(string[] args) =>
        new ChildrenDesignTimeDbContextFactory().CreateDbContext(args);
}
