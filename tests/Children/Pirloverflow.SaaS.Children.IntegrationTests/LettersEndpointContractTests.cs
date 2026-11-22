using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.Children.WebApi.Endpoints;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class LettersEndpointContractTests
{
    [Fact]
    public async Task Invalid_submission_returns_field_errors_as_problem_details()
    {
        await using var server = await StartServerAsync();
        using var request = CreateSubmission(JsonContent.Create(new SubmitLetterRequest
        {
            ChildName = "",
            ChildEmail = "not-an-email",
            Text = ""
        }));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("validation_failed", problem.RootElement.GetProperty("code").GetString());
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("childName", out _));
        Assert.True(errors.TryGetProperty("childEmail", out _));
        Assert.True(errors.TryGetProperty("text", out _));
    }

    [Fact]
    public async Task Unsupported_media_type_returns_problem_details()
    {
        await using var server = await StartServerAsync();
        using var request = CreateSubmission(new StringContent("{}", Encoding.UTF8, "text/plain"));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("unsupported_media_type", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Idempotency_conflict_returns_problem_details()
    {
        await using var server = await StartServerAsync(commitOutcome: SubmissionCommitOutcome.Conflict);
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("idempotency_conflict", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal("conflict", problem.RootElement.GetProperty("outcome").GetString());
    }

    [Theory]
    [InlineData(SubmissionCommitOutcome.RolledBack, "submission_unavailable")]
    [InlineData(SubmissionCommitOutcome.Unknown, "submission_outcome_unknown")]
    public async Task Unconfirmed_commit_returns_service_unavailable_problem_details(
        SubmissionCommitOutcome outcome,
        string expectedCode)
    {
        await using var server = await StartServerAsync(commitOutcome: outcome);
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(expectedCode, problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(outcome == SubmissionCommitOutcome.Unknown ? "unknown" : "notRegistered",
            problem.RootElement.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Unexpected_storage_failure_returns_unknown_outcome_problem_details()
    {
        await using var server = await StartServerAsync(failRead: true);
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("unexpected_error", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal("unknown", problem.RootElement.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Oversized_serialized_event_returns_payload_too_large_problem_details()
    {
        await using var server = await StartServerAsync(serializeTooLarge: true);
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("submission_too_large", problem.RootElement.GetProperty("code").GetString());
    }

    private static async Task<TestServer> StartServerAsync(
        SubmissionCommitOutcome commitOutcome = SubmissionCommitOutcome.Registered,
        bool failRead = false,
        bool serializeTooLarge = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(new SubmitLetterHandler(
            new TestSubmissionStore(commitOutcome, failRead),
            serializeTooLarge ? new TooLargeSerializer() : new TestSerializer(),
            TimeProvider.System));
        var app = builder.Build();
        app.MapLettersEndpoints();
        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?.Addresses;
        var address = Assert.Single(addresses!);
        return new TestServer(app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private static HttpRequestMessage CreateSubmission(HttpContent content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters") { Content = content };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        return request;
    }

    private static SubmitLetterRequest ValidRequest() => new()
    {
        ChildName = "Bambino Test",
        ChildEmail = "bambino@example.invalid",
        Text = "Una letterina sintetica."
    };

    private sealed class TestServer(WebApplication application, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await application.DisposeAsync();
        }
    }

    private sealed class TestSubmissionStore(
        SubmissionCommitOutcome commitOutcome,
        bool failRead) : ISubmissionStore
    {
        public Task<StoredSubmission?> FindByRequestIdAsync(Guid requestId, CancellationToken cancellationToken) =>
            failRead
                ? Task.FromException<StoredSubmission?>(new InvalidOperationException("Controlled test failure."))
                : Task.FromResult<StoredSubmission?>(null);

        public Task<SubmissionCommitOutcome> CommitAsync(
            SubmissionCommit submission,
            CancellationToken cancellationToken) =>
            Task.FromResult(commitOutcome);
    }

    private sealed class TestSerializer : ISubmissionEventSerializer
    {
        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent) =>
            new("{}"u8.ToArray(), null, null);
    }

    private sealed class TooLargeSerializer : ISubmissionEventSerializer
    {
        public SerializedIntegrationEvent Serialize(ChildrenLetterSubmittedV1 integrationEvent) =>
            throw new IntegrationEventTooLargeException();
    }
}
