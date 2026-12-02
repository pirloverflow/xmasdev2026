namespace Pirloverflow.SaaS.Children.Application.Abstractions;

public interface ILetterRegistrationLookup
{
    Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken);
}

public sealed record LetterRegistrationReceipt(
    Guid RequestId,
    Guid LetterId,
    DateTimeOffset SubmittedAtUtc,
    string? RequestBodyHash,
    string ChildName,
    string ChildEmail,
    string OriginalText,
    Guid DomainEventId = default);
