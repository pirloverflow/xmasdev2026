namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class LetterRecord
{
    public Guid LetterId { get; set; }

    public required string ChildName { get; set; }

    public required string ChildEmail { get; set; }

    public required string OriginalText { get; set; }

    public DateTimeOffset SubmittedAtUtc { get; set; }

    public int AggregateVersion { get; set; }

    public Guid? ChildReference { get; set; }

    public int? SeasonYear { get; set; }

    public int? RegistrationVersion { get; set; }
}
