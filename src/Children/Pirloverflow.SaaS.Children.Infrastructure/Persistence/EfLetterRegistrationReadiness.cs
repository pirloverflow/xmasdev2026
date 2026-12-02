using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Application.Abstractions;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class EfLetterRegistrationReadiness(
    IDbContextFactory<ChildrenDbContext> contextFactory,
    ChildrenCesReadiness cesReadiness) : ILetterRegistrationReadiness
{
    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await cesReadiness.IsReadyAsync(context, cancellationToken);
    }
}
