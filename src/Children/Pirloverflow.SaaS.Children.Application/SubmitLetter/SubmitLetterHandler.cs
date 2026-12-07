using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;
using RegisterLetterCommand = Pirloverflow.SaaS.Children.Domain.Letters.RegisterLetter;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public sealed class SubmitLetterHandler(
    RegisterLetterHandler registerLetterHandler,
    TimeProvider timeProvider)
{
    public async Task<SubmissionResult> HandleAsync(
        Guid requestId,
        SubmitLetterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RegisterLetterCommand(
            new LetterId(Guid.NewGuid().ToString("D")),
            requestId,
            Guid.NewGuid(),
            request.ChildName,
            request.ChildEmail,
            request.Text,
            timeProvider.GetUtcNow());

        await registerLetterHandler.HandleAsync(command, cancellationToken);

        return new SubmissionResult(
            requestId,
            command.LetterId,
            command.SubmittedAtUtc);
    }
}
