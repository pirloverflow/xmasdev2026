using Muflone.Messages.Commands;

namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed class RegisterLetter : Command
{
    public RegisterLetter(
        LetterId letterId,
        Guid requestId,
        Guid childReference,
        string childName,
        string childEmail,
        string originalText,
        DateTimeOffset submittedAtUtc)
        : base(letterId)
    {
        LetterId = letterId;
        RequestId = requestId;
        ChildReference = childReference;
        ChildName = childName;
        ChildEmail = childEmail;
        OriginalText = originalText;
        SubmittedAtUtc = submittedAtUtc;
    }

    public LetterId LetterId { get; }

    public Guid RequestId { get; }

    public Guid ChildReference { get; }

    public string ChildName { get; }

    public string ChildEmail { get; }

    public string OriginalText { get; }

    public DateTimeOffset SubmittedAtUtc { get; }
}