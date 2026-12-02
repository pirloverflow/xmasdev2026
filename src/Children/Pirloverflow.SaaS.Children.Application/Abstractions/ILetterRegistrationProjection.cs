using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ILetterRegistrationProjection
{
    Task HandoffAsync(LetterRegistered registered, CancellationToken cancellationToken);

    Task RebuildProjectionAsync(LetterRegistered registered, CancellationToken cancellationToken);
}
