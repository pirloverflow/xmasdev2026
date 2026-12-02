namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ILetterRegistrationReadiness
{
    Task<bool> IsReadyAsync(CancellationToken cancellationToken);
}
