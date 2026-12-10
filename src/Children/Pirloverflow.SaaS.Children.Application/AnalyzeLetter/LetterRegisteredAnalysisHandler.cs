using Microsoft.Extensions.Logging;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

public interface ILetterWishAnalyzer
{
    Task<IReadOnlyList<AnalyzedWish>> AnalyzeAsync(string text, CancellationToken cancellationToken);
}

public interface IAnalyzedLetterPublisher
{
    Task PublishAsync(LetterRegistered fact, IReadOnlyList<AnalyzedWish> wishes, CancellationToken cancellationToken);
}

public sealed class InvalidWishEvidenceException()
    : Exception("The analysis returned invalid wish evidence.");

public sealed class LetterRegisteredAnalysisHandler(
    ILetterWishAnalyzer analyzer,
    IAnalyzedLetterPublisher publisher,
    ILoggerFactory loggerFactory) : DomainEventHandlerAsync<LetterRegistered>(loggerFactory)
{
    public override async Task HandleAsync(LetterRegistered fact, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        // ArgumentNullException.ThrowIfNull(fact);
        var wishes = await analyzer.AnalyzeAsync(fact.OriginalText, cancellationToken);
        // if (!WishEvidenceValidator.IsValid(fact.OriginalText, wishes))
        //     throw new InvalidWishEvidenceException();

        if (wishes.Count == 0)
        {
            Logger.LogInformation("Letter analysis for event {EventId} finished with no wishes.", fact.MessageId);
            return;
        }

        await publisher.PublishAsync(fact, wishes, cancellationToken);
        Logger.LogInformation("Letter analysis for event {EventId} was published.", fact.MessageId);
    }
}
