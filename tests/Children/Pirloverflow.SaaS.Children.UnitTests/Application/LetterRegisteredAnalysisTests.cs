using Microsoft.Extensions.Logging.Abstractions;
using Muflone.Messages.Events;
using Muflone.Messages;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class LetterRegisteredAnalysisTests
{
    [Fact]
    public async Task Valid_wishes_are_forwarded_with_original_fact()
    {
        var fact = NewFact();
        var wishes = new[] { new AnalyzedWish("due trenini", "due") };
        var publisher = new RecordingPublisher();
        var handler = new LetterRegisteredAnalysisHandler(new StubAnalyzer(wishes), publisher, NullLoggerFactory.Instance);

        Assert.IsAssignableFrom<DomainEventHandlerAsync<LetterRegistered>>(handler);
        await ((IMessageHandlerAsync<LetterRegistered>)handler).HandleAsync(fact, CancellationToken.None);

        Assert.Same(fact, publisher.Fact);
        Assert.Equal(wishes, publisher.Wishes);
    }

    [Fact]
    public async Task Empty_analysis_is_discarded_without_publication()
    {
        var publisher = new RecordingPublisher();
        var handler = new LetterRegisteredAnalysisHandler(new StubAnalyzer([]), publisher, NullLoggerFactory.Instance);

        await handler.HandleAsync(NewFact(), CancellationToken.None);

        Assert.Null(publisher.Fact);
    }

    [Fact]
    public async Task Invalid_evidence_is_an_error_not_an_empty_result()
    {
        var publisher = new RecordingPublisher();
        var handler = new LetterRegisteredAnalysisHandler(
            new StubAnalyzer([new AnalyzedWish("regalo inventato", null)]), publisher, NullLoggerFactory.Instance);

        await Assert.ThrowsAsync<InvalidWishEvidenceException>(() =>
            handler.HandleAsync(NewFact(), CancellationToken.None));
        Assert.Null(publisher.Fact);
    }

    [Fact]
    public async Task Analyzer_failure_is_propagated_without_publication()
    {
        var publisher = new RecordingPublisher();
        var handler = new LetterRegisteredAnalysisHandler(new FailingAnalyzer(), publisher, NullLoggerFactory.Instance);

        await Assert.ThrowsAsync<TimeoutException>(() => handler.HandleAsync(NewFact(), CancellationToken.None));
        Assert.Null(publisher.Fact);
    }

    private static LetterRegistered NewFact() => new(
        Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
        "Ada", "ada@example.test", "Vorrei due trenini.", DateTimeOffset.UtcNow, 1);

    private sealed class StubAnalyzer(IReadOnlyList<AnalyzedWish> wishes) : ILetterWishAnalyzer
    {
        public Task<IReadOnlyList<AnalyzedWish>> AnalyzeAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(wishes);
    }

    private sealed class FailingAnalyzer : ILetterWishAnalyzer
    {
        public Task<IReadOnlyList<AnalyzedWish>> AnalyzeAsync(string text, CancellationToken cancellationToken) =>
            throw new TimeoutException();
    }

    private sealed class RecordingPublisher : IAnalyzedLetterPublisher
    {
        public LetterRegistered? Fact { get; private set; }
        public IReadOnlyList<AnalyzedWish>? Wishes { get; private set; }

        public Task PublishAsync(LetterRegistered fact, IReadOnlyList<AnalyzedWish> wishes, CancellationToken cancellationToken)
        {
            Fact = fact;
            Wishes = wishes;
            return Task.CompletedTask;
        }
    }
}
