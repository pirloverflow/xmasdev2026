using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class EfLetterRegistrationLookup(MufloneLetterEventReader reader) : ILetterRegistrationLookup
{
    public async Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken)
    {
        LetterRegistered? registered;
        try
        {
            registered = await reader.FindByRequestIdAsync(requestId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (DbUpdateException exception)
        {
            throw new LetterRegistrationLookupException(exception);
        }
        catch (DbException exception)
        {
            throw new LetterRegistrationLookupException(exception);
        }
        if (registered is null)
        {
            return null;
        }

        return new LetterRegistrationReceipt(
            registered.RequestId,
            Guid.Parse(registered.LetterId.Value),
            registered.SubmittedAtUtc,
            LetterRequestBodyHash.Compute(
                registered.ChildName,
                registered.ChildEmail,
                registered.OriginalText),
            registered.ChildName,
            registered.ChildEmail,
            registered.OriginalText,
            registered.MessageId);
    }
}
