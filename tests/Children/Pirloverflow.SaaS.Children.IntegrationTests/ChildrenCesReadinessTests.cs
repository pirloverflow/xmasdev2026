using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class ChildrenCesReadinessTests
{
    [Fact]
    public async Task Submission_is_not_registered_when_CES_configuration_is_missing()
    {
        var options = new DbContextOptionsBuilder<ChildrenDbContext>()
            .UseSqlServer(
                "Server=localhost;Database=saas;User Id=none;Password=none;Connect Timeout=1;TrustServerCertificate=True")
            .Options;
        var configuration = new ConfigurationBuilder().Build();
        var store = new EfSubmissionStore(
            new TestDbContextFactory(options),
            new ChildrenCesReadiness(configuration));
        var letterId = Guid.NewGuid();

        var outcome = await store.CommitAsync(
            new SubmissionCommit(
                Guid.NewGuid(),
                new LetterId(letterId.ToString("D")),
                Guid.NewGuid(),
                "Bambino Demo",
                "bambino@example.invalid",
                "Testo sintetico.",
                DateTimeOffset.UtcNow,
                1,
                Encoding.UTF8.GetBytes("{}"),
                null,
                null),
            CancellationToken.None);

        Assert.Equal(SubmissionCommitOutcome.RolledBack, outcome);
    }

    private sealed class TestDbContextFactory(DbContextOptions<ChildrenDbContext> options)
        : IDbContextFactory<ChildrenDbContext>
    {
        public ChildrenDbContext CreateDbContext() => new(options);

        public Task<ChildrenDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
