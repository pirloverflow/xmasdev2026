namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public enum LetterRegistrationWriteFailure
{
    RollbackCandidate,
    Unknown
}

public sealed class LetterRegistrationPersistenceException(
    LetterRegistrationWriteFailure failure,
    Exception innerException) : Exception("The letter registration write did not return a confirmed result.", innerException)
{
    public LetterRegistrationWriteFailure Failure { get; } = failure;
}

public sealed class LetterRegistrationLookupException(Exception innerException)
    : Exception("The authoritative letter registration could not be verified.", innerException);
