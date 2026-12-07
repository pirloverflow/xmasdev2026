using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Muflone;
using Muflone.Core;
using Muflone.Persistence;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.WebApi.Endpoints;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

public sealed class LettersEndpointContractTests
{
    [Fact]
    public async Task Valid_submission_returns_created_receipt_after_repository_save()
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
        Assert.Equal(1, server.Repository.SaveCount);
        Assert.Equal(receipt.RequestId, server.Repository.CommitId);
        Assert.Equal(receipt.LetterId.ToString("D"), Assert.IsType<Letter>(server.Repository.Aggregate).LetterId.Value);
    }

    [Fact]
    public async Task Invalid_submission_returns_field_errors_without_saving()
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
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("childName", out _));
        Assert.True(errors.TryGetProperty("childEmail", out _));
        Assert.True(errors.TryGetProperty("text", out _));
        Assert.Equal(0, server.Repository.SaveCount);
    }

    [Fact]
    public async Task Unsupported_media_type_returns_problem_details()
    {
        await using var server = await StartServerAsync();
        using var request = CreateSubmission(new StringContent("{}", Encoding.UTF8, "text/plain"));

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Missing_request_id_returns_bad_request()
    {
        await using var server = await StartServerAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
        {
            Content = JsonContent.Create(ValidRequest())
        };

        using var response = await server.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, server.Repository.SaveCount);
    }

    private static async Task<TestServer> StartServerAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var repository = new RecordingRepository();
        var commandHandler = new RegisterLetterHandler(repository, NullLoggerFactory.Instance);
        builder.Services.AddSingleton(new SubmitLetterHandler(commandHandler, TimeProvider.System));
        var app = builder.Build();
        app.MapLettersEndpoints();
        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?.Addresses;
        var address = Assert.Single(addresses!);
        return new TestServer(app, new HttpClient { BaseAddress = new Uri(address) }, repository);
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
        ChildEmail = "bambino@example.test",
        Text = "Una letterina sintetica."
    };

    private sealed class TestServer(
        WebApplication application,
        HttpClient client,
        RecordingRepository repository) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public RecordingRepository Repository { get; } = repository;

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await application.DisposeAsync();
        }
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
            CancellationToken cancellationToken = default) =>
            SaveAsync(aggregate, commitId, cancellationToken);

        public void Dispose()
        {
        }
    }
}
