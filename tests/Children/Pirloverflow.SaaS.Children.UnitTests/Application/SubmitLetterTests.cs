using Muflone;
using Muflone.Core;
using Muflone.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class SubmitLetterTests
{
    [Fact]
    public async Task Handle_creates_register_command_and_saves_the_aggregate()
    {
        var submittedAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        var requestId = Guid.NewGuid();
        var request = new SubmitLetterRequest
        {
            ChildName = " Ada ",
            ChildEmail = "ada@example.test",
            Text = " Dear Santa "
        };
        var repository = new RecordingRepository();
        var commandHandler = new RegisterLetterHandler(repository, NullLoggerFactory.Instance, new LetterEventSizeValidator());
        var handler = new SubmitLetterHandler(commandHandler, new FixedTimeProvider(submittedAt));

        var result = await handler.HandleAsync(requestId, request, CancellationToken.None);

        Assert.Equal(requestId, result.RequestId);
        Assert.Equal(submittedAt, result.SubmittedAtUtc);
        Assert.NotEqual(Guid.Empty, Guid.Parse(result.LetterId.Value));
        Assert.Equal(requestId, repository.CommitId);
        Assert.Equal(1, repository.SaveCount);

        var letter = Assert.IsType<Letter>(repository.Aggregate);
        Assert.Equal(result.LetterId, letter.LetterId);
        Assert.Equal(request.ChildName, letter.ChildName);
        Assert.Equal(request.ChildEmail, letter.ChildEmail);
        Assert.Equal(request.Text, letter.OriginalText);
        var registered = Assert.IsType<LetterRegistered>(
            Assert.Single(((IAggregate)letter).GetUncommittedEvents().Cast<object>()));
        Assert.Equal(requestId, registered.RequestId);
        Assert.Equal(letter.LetterId, registered.LetterId);
        Assert.Equal(submittedAt, registered.SubmittedAtUtc);
    }

    private sealed class RecordingRepository : IRepository
    {
        public IAggregate? Aggregate { get; private set; }

        public Guid CommitId { get; private set; }

        public int SaveCount { get; private set; }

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
            CancellationToken cancellationToken = default)
        {
            Aggregate = aggregate;
            CommitId = commitId;
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task SaveAsync(
            IAggregate aggregate,
            Guid commitId,
            Action<IDictionary<string, object>> updateHeaders,
            CancellationToken cancellationToken = default)
        {
            updateHeaders(new Dictionary<string, object>());
            return SaveAsync(aggregate, commitId, cancellationToken);
        }

        public void Dispose()
        {
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
