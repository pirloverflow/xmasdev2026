using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Infrastructure.Analysis;

namespace Pirloverflow.SaaS.Children.UnitTests.Infrastructure;

public sealed class AgentLetterWishAnalyzerTests
{
    [Fact]
    public void Parses_valid_structured_output_including_empty_wishes()
    {
        var wishes = AgentLetterWishAnalyzer.ParseResponse(
            """{"wishes":[{"originalText":"due libri","originalQuantityText":"due"}]}""");
        Assert.Equal("due libri", Assert.Single(wishes).OriginalText);
        Assert.Empty(AgentLetterWishAnalyzer.ParseResponse("""{"wishes":[]}"""));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"wishes":null}""")]
    [InlineData("""{"wishes":[],"unexpected":1}""")]
    [InlineData("""{"wishes":[],"wishes":[]}""")]
    [InlineData("""{"wishes":[{"originalText":"un libro"}]}""")]
    [InlineData("""{"wishes":[{"originalText":null,"originalQuantityText":null}]}""")]
    [InlineData("not json")]
    public void Rejects_invalid_structured_output(string json)
    {
        Assert.Throws<InvalidAnalysisResponseException>(() => AgentLetterWishAnalyzer.ParseResponse(json));
    }

    [Fact]
    public async Task Analyzer_uses_structured_format_and_accepts_completed_response()
    {
        var agent = new StubAgent(new AgentResponse(new ChatMessage(ChatRole.Assistant,
            """{"wishes":[{"originalText":"un libro","originalQuantityText":"un"}]}"""))
        {
            FinishReason = ChatFinishReason.Stop
        });
        var analyzer = new AgentLetterWishAnalyzer(agent, TimeSpan.FromSeconds(5));

        var wishes = await analyzer.AnalyzeAsync("un libro", CancellationToken.None);

        Assert.Equal("un libro", Assert.Single(wishes).OriginalText);
        Assert.IsType<ChatResponseFormatJson>(agent.Options?.ResponseFormat);
    }

    [Fact]
    public async Task Analyzer_distinguishes_truncated_and_filtered_responses()
    {
        var agent = new StubAgent(new AgentResponse(new ChatMessage(ChatRole.Assistant, """{"wishes":[]}"""))
        {
            FinishReason = ChatFinishReason.Length
        });
        var analyzer = new AgentLetterWishAnalyzer(agent, TimeSpan.FromSeconds(5));

        await Assert.ThrowsAsync<AnalysisTruncatedException>(() =>
            analyzer.AnalyzeAsync("un libro", CancellationToken.None));

        agent.Response.FinishReason = ChatFinishReason.ContentFilter;
        await Assert.ThrowsAsync<AnalysisRefusedException>(() =>
            analyzer.AnalyzeAsync("un libro", CancellationToken.None));
    }

    [Fact]
    public async Task Analyzer_reports_timeout_without_turning_it_into_discard()
    {
        var agent = new StubAgent(new AgentResponse(), waitForCancellation: true);
        var analyzer = new AgentLetterWishAnalyzer(agent, TimeSpan.FromMilliseconds(20));

        await Assert.ThrowsAsync<TimeoutException>(() => analyzer.AnalyzeAsync("un libro", CancellationToken.None));
    }

    private sealed class StubAgent(AgentResponse response, bool waitForCancellation = false) : AIAgent
    {
        public AgentResponse Response { get; } = response;
        public AgentRunOptions? Options { get; private set; }

        protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        protected override ValueTask<AgentSession> DeserializeSessionCoreAsync(
            JsonElement serializedState, JsonSerializerOptions? jsonSerializerOptions = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        protected override ValueTask<JsonElement> SerializeSessionCoreAsync(
            AgentSession session, JsonSerializerOptions? jsonSerializerOptions = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        protected override async Task<AgentResponse> RunCoreAsync(
            IEnumerable<ChatMessage> messages,
            AgentSession? session = null,
            AgentRunOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Options = options;
            if (waitForCancellation)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            return Response;
        }

        protected override IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
            IEnumerable<ChatMessage> messages,
            AgentSession? session = null,
            AgentRunOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
