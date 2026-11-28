using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.IntegrationTests.Messaging;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
[Trait("Category", "LiveCes")]
public sealed class ChangeEventStreamingRecoveryTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task CES_delivers_a_committed_event_after_WebApi_restart_without_a_second_submission()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var database = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var ces = await LetterSubmittedProbe.StartPausedAsync(
            GetRequiredEnvironmentVariable("CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING"));
        var probeActivity = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == LetterSubmittedProbe.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => probeActivity.TrySetResult(activity)
        };
        ActivitySource.AddActivityListener(activityListener);
        var requestId = Guid.NewGuid();
        const string childName = "Bambino CES Recovery";
        const string childEmail = "recovery@example.invalid";
        const string text = "Contenuto sintetico dopo il riavvio: vorrei un razzo immaginario.";

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
        {
            Content = JsonContent.Create(new { childName, childEmail, text })
        };
        request.Headers.Add("Idempotency-Key", requestId.ToString("D"));
        using var response = await api.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var receipt = await response.Content.ReadFromJsonAsync<SubmissionReceipt>()
            ?? throw new InvalidOperationException("The response did not contain a submission receipt.");
        await fixture.RestartAsync();
        ces.StartReading();

        var received = await ces.ReadNextAsync(TimeSpan.FromMinutes(3));
        var receivedActivity = await probeActivity.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var snapshot = await database.GetFromJsonAsync<DatabaseSnapshot>($"/snapshot/{requestId:D}")
            ?? throw new InvalidOperationException("The database probe returned an empty response.");
        Assert.Equal(1, snapshot.IntegrationEventCount);
        Assert.Equal(snapshot.EventId, received.EventId);
        Assert.Equal(receipt.LetterId, received.LetterId);
        Assert.Equal(requestId, received.RequestId);
        AssertV2Payload(received.PayloadJson, received.EventId, receipt, childName, childEmail, text);
        Assert.Equal(requestId.ToString("D"), receivedActivity.GetTagItem("children.request_id"));
        Assert.Equal(received.LetterId.ToString("D"), receivedActivity.GetTagItem("children.letter_id"));
        Assert.Equal(received.EventId.ToString("D"), receivedActivity.GetTagItem("children.event_id"));
        await Assert.ThrowsAsync<TimeoutException>(() => ces.ReadNextAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(1, ces.DeliveryCount);
    }

    private static void AssertV2Payload(
        string payloadJson,
        Guid eventId,
        SubmissionReceipt receipt,
        string childName,
        string childEmail,
        string text)
    {
        using var document = JsonDocument.Parse(payloadJson);
        var root = document.RootElement;
        var data = root.GetProperty("data");
        Assert.Equal("children.letter-submitted.v2", root.GetProperty("type").GetString());
        Assert.Equal(eventId, root.GetProperty("id").GetGuid());
        Assert.Equal(receipt.LetterId, root.GetProperty("correlationid").GetGuid());
        Assert.Equal(receipt.RequestId, root.GetProperty("causationid").GetGuid());
        Assert.Equal(receipt.SubmittedAt, root.GetProperty("time").GetDateTimeOffset());
        Assert.Equal(childName, data.GetProperty("childName").GetString());
        Assert.Equal(childEmail, data.GetProperty("childEmail").GetString());
        Assert.Equal(text, data.GetProperty("originalText").GetString());
        Assert.NotEmpty(data.GetProperty("wishes").EnumerateArray());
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

    private static string GetRequiredEnvironmentVariable(string name) =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))
            ? Environment.GetEnvironmentVariable(name)!
            : throw new InvalidOperationException($"The required test setting '{name}' is not configured.");

    private sealed record DatabaseSnapshot(int IntegrationEventCount, Guid? EventId);
}
