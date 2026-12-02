using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Muflone;
using Muflone.Core;
using Muflone.Persistence;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.Diagnostics;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class SubmissionDiagnosticsTests
{
    [Fact]
    public async Task Submission_trace_contains_only_correlation_ids_and_outcome()
    {
        const string privateName = "PRIVATE_NAME_MARKER";
        const string privateEmail = "private@example.invalid";
        const string privateText = "PRIVATE_LETTER_MARKER";
        Activity? stoppedActivity = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == LetterProcessDiagnostics.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => stoppedActivity = activity
        };
        ActivitySource.AddActivityListener(listener);

        var requestId = Guid.NewGuid();
        var logger = new CapturingLogger<SubmitLetterHandler>();
        var handler = new SubmitLetterHandler(
            new SuccessfulSubmissionRepository(),
            new EmptyRegistrationLookup(),
            new ReadyRegistrationGate(),
            TimeProvider.System,
            2026,
            logger);
        var result = await handler.HandleAsync(requestId, new SubmitLetterRequest
        {
            ChildName = privateName,
            ChildEmail = privateEmail,
            Text = privateText
        }, CancellationToken.None);

        Assert.Equal(SubmissionResultKind.Registered, result.Kind);
        var activity = Assert.IsType<Activity>(stoppedActivity);
        var tags = activity.Tags.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        Assert.Equal(requestId.ToString("D"), tags["children.request_id"]);
        Assert.Equal(result.LetterId!.Value, tags["children.letter_id"]);
        Assert.False(tags.ContainsKey("children.event_id"));
        Assert.Equal(nameof(SubmissionResultKind.Registered), tags["children.submission.outcome"]);

        var diagnosticText = string.Join(
            Environment.NewLine,
            activity.DisplayName,
            string.Join(Environment.NewLine, tags.Select(pair => $"{pair.Key}={pair.Value}")),
            string.Join(Environment.NewLine, logger.Messages));
        Assert.Contains(requestId.ToString("D"), diagnosticText, StringComparison.Ordinal);
        Assert.DoesNotContain(privateName, diagnosticText, StringComparison.Ordinal);
        Assert.DoesNotContain(privateEmail, diagnosticText, StringComparison.Ordinal);
        Assert.DoesNotContain(privateText, diagnosticText, StringComparison.Ordinal);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private sealed class SuccessfulSubmissionRepository : IRepository
    {
        public Task<TAggregate?> GetByIdAsync<TAggregate>(
            IDomainId id,
            CancellationToken cancellationToken = default)
            where TAggregate : class, IAggregate =>
            Task.FromResult<TAggregate?>(null);

        public Task<TAggregate?> GetByIdAsync<TAggregate>(
            IDomainId id,
            long version,
            CancellationToken cancellationToken = default)
            where TAggregate : class, IAggregate =>
            Task.FromResult<TAggregate?>(null);

        public Task SaveAsync(
            IAggregate aggregate,
            Guid commitId,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveAsync(
            IAggregate aggregate,
            Guid commitId,
            Action<IDictionary<string, object>> updateHeaders,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Dispose()
        {
        }
    }

    private sealed class EmptyRegistrationLookup : ILetterRegistrationLookup
    {
        public Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
            Guid requestId,
            CancellationToken cancellationToken) =>
            Task.FromResult<LetterRegistrationReceipt?>(null);
    }

    private sealed class ReadyRegistrationGate : ILetterRegistrationReadiness
    {
        public Task<bool> IsReadyAsync(CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }
}
