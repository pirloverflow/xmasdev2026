using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Messaging;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class ChildrenDomainEventBusTests
{
    [Fact]
    public async Task Dispatches_fact_to_handler_and_publisher()
    {
        var publisher = new RecordingPublisher();
        var services = new ServiceCollection().AddLogging()
            .AddSingleton<ILetterWishAnalyzer>(new FakeAnalyzer())
            .AddSingleton<IAnalyzedLetterPublisher>(publisher)
            .AddScoped<LetterRegisteredAnalysisHandler>();
        await using var provider = services.BuildServiceProvider();
        var bus = new ChildrenDomainEventBus(provider.GetRequiredService<IServiceScopeFactory>(), new RecordingLogger());
        var fact = NewFact();

        await bus.PublishAsync(fact, CancellationToken.None);

        Assert.Same(fact, publisher.Fact);
    }

    [Fact]
    public async Task Failure_is_reported_without_message_or_letter_content()
    {
        var logger = new RecordingLogger();
        var services = new ServiceCollection().AddLogging()
            .AddSingleton<ILetterWishAnalyzer>(new FakeAnalyzer(fail: true))
            .AddSingleton<IAnalyzedLetterPublisher>(new RecordingPublisher())
            .AddScoped<LetterRegisteredAnalysisHandler>();
        await using var provider = services.BuildServiceProvider();
        var bus = new ChildrenDomainEventBus(provider.GetRequiredService<IServiceScopeFactory>(), logger);
        var fact = NewFact();

        await bus.PublishAsync(fact, CancellationToken.None);

        var logged = Assert.Single(logger.Messages);
        Assert.Contains("InvalidOperationException", logged);
        Assert.DoesNotContain(fact.OriginalText, logged);
        Assert.DoesNotContain(fact.ChildEmail, logged);
        Assert.DoesNotContain("private diagnostic", logged);
    }

    private static LetterRegistered NewFact() => new(
        Guid.NewGuid(), Guid.NewGuid(), new LetterId(Guid.NewGuid().ToString("D")),
        "Ada", "ada@example.test", "un libro", DateTimeOffset.UtcNow, 1);

    private sealed class FakeAnalyzer(bool fail = false) : ILetterWishAnalyzer
    {
        public Task<IReadOnlyList<AnalyzedWish>> AnalyzeAsync(string text, CancellationToken cancellationToken) =>
            fail
                ? throw new InvalidOperationException("private diagnostic")
                : Task.FromResult<IReadOnlyList<AnalyzedWish>>([new AnalyzedWish("un libro", "un")]);
    }

    private sealed class RecordingPublisher : IAnalyzedLetterPublisher
    {
        public LetterRegistered? Fact { get; private set; }
        public Task PublishAsync(LetterRegistered fact, IReadOnlyList<AnalyzedWish> wishes, CancellationToken cancellationToken)
        {
            Fact = fact;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingLogger : ILogger<ChildrenDomainEventBus>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}
