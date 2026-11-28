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
using Pirloverflow.SaaS.Children.Domain.Letters;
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
    public async Task Empty_idempotency_key_returns_bad_request()
    {
        await using var server = await StartServerAsync();
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()), Guid.Empty);

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("validation_failed", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Registered_submission_returns_created_receipt()
    {
        await using var server = await StartServerAsync();
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<SubmissionReceipt>();
        Assert.NotNull(receipt);
        Assert.NotEqual(Guid.Empty, receipt.RequestId);
        Assert.NotEqual(Guid.Empty, receipt.LetterId);
        Assert.Equal(TimeSpan.Zero, receipt.SubmittedAt.Offset);
    }

    [Fact]
    public async Task Existing_submission_returns_ok_with_original_receipt()
    {
        var requestId = Guid.NewGuid();
        var letterId = Guid.NewGuid();
        var submittedAt = new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero);
        var existing = new LetterRegistrationReceipt(
            requestId,
            letterId,
            submittedAt,
            null,
            "Bambino Test",
            "bambino@example.invalid",
            "Una letterina sintetica.");
        await using var server = await StartServerAsync(existingSubmission: existing);
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()), requestId);

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<SubmissionReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(requestId, receipt.RequestId);
        Assert.Equal(letterId, receipt.LetterId);
        Assert.Equal(submittedAt, receipt.SubmittedAt);
    }

    [Fact]
    public async Task Structured_v2_route_returns_gone_without_registration_dependencies()
    {
        await using var server = await StartServerAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/children/v2/letters")
        {
            Content = JsonContent.Create(new { childName = "Name", childEmail = "name@example.test", text = "Text" })
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("structured_submission_retired", problem.RootElement.GetProperty("code").GetString());
        Assert.Contains("/api/letters", problem.RootElement.GetProperty("detail").GetString());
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
        await using var server = await StartServerAsync(commitOutcome: LetterRegistrationCommitOutcome.Conflict);
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("idempotency_conflict", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal("conflict", problem.RootElement.GetProperty("outcome").GetString());
    }

    [Theory]
    [InlineData(LetterRegistrationCommitOutcome.RolledBack, "submission_unavailable")]
    [InlineData(LetterRegistrationCommitOutcome.Unknown, "submission_outcome_unknown")]
    public async Task Unconfirmed_commit_returns_service_unavailable_problem_details(
        LetterRegistrationCommitOutcome outcome,
        string expectedCode)
    {
        await using var server = await StartServerAsync(commitOutcome: outcome);
        using var request = CreateSubmission(JsonContent.Create(ValidRequest()));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(expectedCode, problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(outcome == LetterRegistrationCommitOutcome.Unknown ? "unknown" : "notRegistered",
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

    [Fact]
    public async Task Oversized_http_body_returns_payload_too_large()
    {
        await using var server = await StartServerAsync();
        using var request = CreateSubmission(JsonContent.Create(new SubmitLetterRequest
        {
            ChildName = "Name",
            ChildEmail = "name@example.test",
            Text = new string('x', 128 * 1024)
        }));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("submission_too_large", problem.RootElement.GetProperty("code").GetString());
    }

    private static async Task<TestServer> StartServerAsync(
        LetterRegistrationCommitOutcome commitOutcome = LetterRegistrationCommitOutcome.Registered,
        bool failRead = false,
        bool serializeTooLarge = false,
        LetterRegistrationReceipt? existingSubmission = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var store = new TestSubmissionStore(
            serializeTooLarge ? LetterRegistrationCommitOutcome.TooLarge : commitOutcome,
            failRead,
            existingSubmission);
        builder.Services.AddSingleton<ILetterEventStore>(store);
        builder.Services.AddSingleton(new SubmitLetterHandler(store, TimeProvider.System, 2026));
        var app = builder.Build();
        app.MapLettersEndpoints();
        app.MapLettersV2Endpoints();
        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?.Addresses;
        var address = Assert.Single(addresses!);
        return new TestServer(app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private static HttpRequestMessage CreateSubmission(HttpContent content, Guid? requestId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters") { Content = content };
        request.Headers.Add("Idempotency-Key", (requestId ?? Guid.NewGuid()).ToString("D"));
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
        LetterRegistrationCommitOutcome commitOutcome,
        bool failRead,
        LetterRegistrationReceipt? existingSubmission) : ILetterEventStore
    {
        public Task<LetterRegistrationReceipt?> FindByRequestIdAsync(
            Guid requestId,
            CancellationToken cancellationToken) =>
            failRead
                ? Task.FromException<LetterRegistrationReceipt?>(new InvalidOperationException("Controlled test failure."))
                : Task.FromResult(existingSubmission?.RequestId == requestId ? existingSubmission : null);

        public Task<IReadOnlyList<StoredLetterDomainEvent>> ReadStreamAsync(
            Guid letterId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StoredLetterDomainEvent>>([]);

        public Task<LetterRegistrationCommitOutcome> CommitRegistrationAsync(
            LetterRegistrationCommit registration,
            CancellationToken cancellationToken) =>
            Task.FromResult(commitOutcome);
    }
}
