namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed class LetterRegistrationRecoveryHealth
{
    private string? _errorType;

    public bool IsDegraded => Volatile.Read(ref _errorType) is not null;

    public void MarkDegraded(string errorType) =>
        Volatile.Write(ref _errorType, errorType);

    public void MarkHealthy() =>
        Volatile.Write(ref _errorType, null);
}
