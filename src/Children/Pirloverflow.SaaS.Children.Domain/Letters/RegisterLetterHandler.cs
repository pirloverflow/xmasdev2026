using Muflone;
using Muflone.Core;
using Microsoft.Extensions.Logging;
using Muflone.Messages.Commands;
using Muflone.Persistence;

namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed class RegisterLetterHandler(
    IRepository repository,
    ILoggerFactory loggerFactory,
    ILetterEventSizeValidator sizeValidator)
    : CommandHandlerAsync<RegisterLetter>(repository, loggerFactory)
{
    public override async Task HandleAsync(
        RegisterLetter command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var letter = Letter.Register(
            command.LetterId,
            command.RequestId,
            command.ChildReference,
            command.ChildName,
            command.ChildEmail,
            command.OriginalText,
            command.SubmittedAtUtc);

        sizeValidator.Validate(letter, command.RequestId);
        try
        {
            await repository.SaveAsync(letter, command.RequestId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new LetterRegistrationOutcomeUnknownException(exception);
        }
    }
}

public sealed class LetterRegistrationOutcomeUnknownException(Exception innerException)
    : Exception("The letter registration outcome could not be determined.", innerException);

public interface ILetterEventSizeValidator
{
    void Validate(Letter letter, Guid commitId);
}

public sealed class LetterEventTooLargeException()
    : Exception("The serialized letter event exceeds the configured size limit.");