using Muflone;
using Muflone.Core;
using Microsoft.Extensions.Logging;
using Muflone.Messages.Commands;
using Muflone.Persistence;

namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed class RegisterLetterHandler(IRepository repository, ILoggerFactory loggerFactory)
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

        await repository.SaveAsync(letter, command.RequestId, cancellationToken);
    }
}