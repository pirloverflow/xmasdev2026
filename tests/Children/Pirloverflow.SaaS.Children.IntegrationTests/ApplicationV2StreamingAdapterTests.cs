using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.IntegrationTests.Messaging;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class ApplicationV2StreamingAdapterTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [LiveChildrenStreamingFact]
    public async Task Forwards_the_exact_ces_v2_payload_to_the_independent_target_probe()
    {
        Assert.True(fixture.StreamingAdapterEnabled);
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        await using var source = await LetterSubmittedProbe.StartAsync(
            RequiredSetting("CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING"));
        await using var target = await ApplicationV2Probe.StartAsync(
            RequiredSetting("CHILDREN_TEST_TARGET_EVENTHUBS_CONNECTION_STRING"));
        var requestId = Guid.NewGuid();
        const string childName = "Bambino Bridge";
        const string childEmail = "bridge@example.invalid";
        const string originalText = "Caro Babbo Natale, vorrei un razzo immaginario.";

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
        {
            Content = JsonContent.Create(new { childName, childEmail, text = originalText })
        };
        request.Headers.Add("Idempotency-Key", requestId.ToString("D"));
        using var response = await api.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var sourceEventTask = source.ReadNextAsync(TimeSpan.FromMinutes(3));
        var targetPayloadTask = target.ReadNextAsync(TimeSpan.FromMinutes(3));
        await Task.WhenAll(sourceEventTask, targetPayloadTask);
        var sourceEvent = await sourceEventTask;
        var targetPayload = await targetPayloadTask;

        Assert.Equal(sourceEvent.PayloadJson, targetPayload);
        using var document = JsonDocument.Parse(targetPayload);
        var root = document.RootElement;
        var data = root.GetProperty("data");
        Assert.Equal("children.letter-submitted.v2", root.GetProperty("type").GetString());
        Assert.Equal(sourceEvent.EventId, root.GetProperty("id").GetGuid());
        Assert.Equal(sourceEvent.LetterId, root.GetProperty("correlationid").GetGuid());
        Assert.Equal(requestId, root.GetProperty("causationid").GetGuid());
        Assert.Equal(childName, data.GetProperty("childName").GetString());
        Assert.Equal(childEmail, data.GetProperty("childEmail").GetString());
        Assert.Equal(originalText, data.GetProperty("originalText").GetString());
        Assert.NotEmpty(data.GetProperty("wishes").EnumerateArray());
    }

    [LiveChildrenStreamingFact]
    public async Task Discarded_analysis_produces_no_ces_or_target_event()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var database = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var source = await LetterSubmittedProbe.StartAsync(
            RequiredSetting("CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING"));
        await using var target = await ApplicationV2Probe.StartAsync(
            RequiredSetting("CHILDREN_TEST_TARGET_EVENTHUBS_CONNECTION_STRING"));
        var requestId = Guid.NewGuid();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
        {
            Content = JsonContent.Create(new
            {
                childName = "Bambino senza desideri",
                childEmail = "empty@example.invalid",
                text = "Ti auguro un buon Natale."
            })
        };
        request.Headers.Add("Idempotency-Key", requestId.ToString("D"));
        using var response = await api.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var timeoutAt = DateTimeOffset.UtcNow.AddMinutes(2);
        var discarded = false;
        while (DateTimeOffset.UtcNow < timeoutAt)
        {
            var snapshot = await database.GetFromJsonAsync<AnalysisSnapshot>($"/snapshot/{requestId:D}")
                ?? throw new InvalidOperationException("The database probe returned an empty response.");
            if (snapshot.AnalysisState == "Discarded")
            {
                Assert.Equal(0, snapshot.IntegrationEventCount);
                discarded = true;
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        Assert.True(discarded, "The analysis worker did not discard the no-wish letter.");
        var sourceTimeout = Assert.ThrowsAsync<TimeoutException>(
            () => source.ReadNextAsync(TimeSpan.FromSeconds(5)));
        var targetTimeout = Assert.ThrowsAsync<TimeoutException>(
            () => target.ReadNextAsync(TimeSpan.FromSeconds(5)));
        await Task.WhenAll(sourceTimeout, targetTimeout);
    }

    [LiveChildrenStreamingFact]
    public async Task Adapter_restart_replays_the_same_event_from_its_last_safe_checkpoint()
    {
        await fixture.StopResourceAsync("children-streaming-adapter");
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        await using var source = await LetterSubmittedProbe.StartAsync(
            RequiredSetting("CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING"));
        await using var target = await ApplicationV2Probe.StartAsync(
            RequiredSetting("CHILDREN_TEST_TARGET_EVENTHUBS_CONNECTION_STRING"));
        var requestId = Guid.NewGuid();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
        {
            Content = JsonContent.Create(new
            {
                childName = "Bambino recovery adapter",
                childEmail = "adapter-recovery@example.invalid",
                text = "Caro Babbo Natale, vorrei un trenino sintetico."
            })
        };
        request.Headers.Add("Idempotency-Key", requestId.ToString("D"));
        using var response = await api.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var sourceEvent = await source.ReadNextAsync(TimeSpan.FromMinutes(3));
        await Assert.ThrowsAsync<TimeoutException>(
            () => target.ReadNextAsync(TimeSpan.FromSeconds(5)));
        await fixture.RestartStreamingAdapterAsync();

        var targetPayload = await target.ReadNextAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(sourceEvent.PayloadJson, targetPayload);
        using var document = JsonDocument.Parse(targetPayload);
        Assert.Equal(sourceEvent.EventId, document.RootElement.GetProperty("id").GetGuid());
    }

    private static HttpClient CreateLocalClient(Uri endpoint)
    {
        if (!endpoint.IsLoopback && !endpoint.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Aspire test endpoints must be local.");
        }

        return new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        })
        {
            BaseAddress = endpoint
        };
    }

    private static string RequiredSetting(string name) =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))
            ? Environment.GetEnvironmentVariable(name)!
            : throw new InvalidOperationException($"The live streaming gate requires '{name}'.");

    private sealed record AnalysisSnapshot(int IntegrationEventCount, string? AnalysisState);
}

