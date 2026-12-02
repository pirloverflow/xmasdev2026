using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.IntegrationTests.Messaging;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
[Trait("Category", "LiveCes")]
public sealed class ChangeEventStreamingTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task Committed_submission_and_retry_produce_one_exact_CES_event()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var database = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var ces = await StartProbeAsync();
        var requestId = Guid.NewGuid();
        var request = new
        {
            childName = "Bambino CES",
            childEmail = "ces@example.invalid",
            text = "Caro Babbo Natale, vorrei un pupazzo di neve."
        };

        using var first = await SubmitAsync(api, requestId, request);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstReceipt = await first.Content.ReadFromJsonAsync<SubmissionReceipt>()
            ?? throw new InvalidOperationException("The first response did not contain a submission receipt.");

        using var retry = await SubmitAsync(api, requestId, request);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var retryReceipt = await retry.Content.ReadFromJsonAsync<SubmissionReceipt>()
            ?? throw new InvalidOperationException("The retry response did not contain a submission receipt.");
        Assert.Equal(firstReceipt, retryReceipt);

        var snapshot = await WaitForEventAsync(database, requestId);
        Assert.Equal(1, snapshot.RequestCount);
        Assert.Equal(1, snapshot.LetterCount);
        Assert.Equal(1, snapshot.IntegrationEventCount);
        var eventId = Assert.IsType<Guid>(snapshot.EventId);

        var received = await ces.ReadNextAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(eventId, received.EventId);
        Assert.Equal(firstReceipt.LetterId, received.LetterId);
        Assert.Equal(requestId, received.RequestId);
        Assert.Equal(firstReceipt.SubmittedAt, received.OccurredAtUtc);
        AssertV2Payload(received.PayloadJson, eventId, firstReceipt, request.childName, request.childEmail, request.text);
        Assert.Equal(1, ces.DeliveryCount);
        Assert.Equal(1, ces.UniqueEventCount);
        await Assert.ThrowsAsync<TimeoutException>(() => ces.ReadNextAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(1, ces.DeliveryCount);
    }

    [Theory]
    [InlineData(65537, false)]
    [InlineData(120000, true)]
    public async Task CES_preserves_large_application_payload_without_truncation(
        int originalTextBytes,
        bool includeUnicodeAndEscaping)
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var database = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var ces = await StartProbeAsync();
        var requestId = Guid.NewGuid();
        const string childName = "Bambino Payload";
        const string childEmail = "payload@example.invalid";
        var text = CreateTextWithPayloadSize(originalTextBytes, includeUnicodeAndEscaping);
        var request = new { childName, childEmail, text };

        using var response = await SubmitAsync(api, requestId, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<SubmissionReceipt>()
            ?? throw new InvalidOperationException("The response did not contain a submission receipt.");
        var snapshot = await WaitForEventAsync(database, requestId);
        Assert.Equal(1, snapshot.IntegrationEventCount);
        Assert.True(snapshot.PayloadBytes > originalTextBytes);
        Assert.True(snapshot.PayloadBytes <= 131072);
        var eventId = Assert.IsType<Guid>(snapshot.EventId);

        var received = await ces.ReadNextAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(eventId, received.EventId);
        AssertV2Payload(received.PayloadJson, eventId, receipt, childName, childEmail, text);
        Assert.Equal(originalTextBytes, Encoding.UTF8.GetByteCount(text));
        Assert.Equal(snapshot.PayloadBytes, Encoding.UTF8.GetByteCount(received.PayloadJson));
    }

    [Fact]
    public async Task Rolled_back_submission_does_not_reach_CES()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var database = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var ces = await StartProbeAsync();
        var requestId = Guid.NewGuid();

        using (var enabled = await database.PostAsync("/test/fail-projection-domain-event-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        try
        {
            using var response = await SubmitAsync(api, requestId, new
            {
                childName = "Bambino Rollback CES",
                childEmail = "rollback-ces@example.invalid",
                text = "Questa transazione deve essere annullata."
            });
            Assert.False(response.IsSuccessStatusCode);
        }
        finally
        {
            using var disabled = await database.DeleteAsync("/test/fail-projection-domain-event-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        var snapshot = await ReadSnapshotAsync(database, requestId);
        Assert.Equal(0, snapshot.RequestCount);
        Assert.Equal(0, snapshot.LetterCount);
        Assert.Equal(0, snapshot.IntegrationEventCount);
        await Assert.ThrowsAsync<TimeoutException>(() => ces.ReadNextAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(0, ces.DeliveryCount);
    }

    private static async Task<LetterSubmittedProbe> StartProbeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The test Event Hubs receiver setting is not configured.");
        }

        return await LetterSubmittedProbe.StartAsync(connectionString);
    }

    private static string CreateTextWithPayloadSize(int originalTextBytes, bool includeUnicodeAndEscaping)
    {
        const string suffix = " Caro Babbo Natale, vorrei un libro.";
        var initialText = includeUnicodeAndEscaping ? "雪🎄\n\"quoted\"\\path" : string.Empty;
        var currentSize = Encoding.UTF8.GetByteCount(initialText + suffix);
        if (originalTextBytes < currentSize)
        {
            throw new ArgumentOutOfRangeException(nameof(originalTextBytes));
        }

        return initialText + new string('x', originalTextBytes - currentSize) + suffix;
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
        Assert.Equal(receipt.SubmittedAt, root.GetProperty("time").GetDateTimeOffset());
        Assert.Equal(receipt.LetterId, root.GetProperty("correlationid").GetGuid());
        Assert.Equal(receipt.RequestId, root.GetProperty("causationid").GetGuid());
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

    private static async Task<HttpResponseMessage> SubmitAsync(HttpClient client, Guid requestId, object payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("Idempotency-Key", requestId.ToString("D"));
        return await client.SendAsync(request);
    }

    private static async Task<DatabaseSnapshot> ReadSnapshotAsync(HttpClient client, Guid requestId) =>
        await client.GetFromJsonAsync<DatabaseSnapshot>($"/snapshot/{requestId:D}")
        ?? throw new InvalidOperationException("The database probe returned an empty response.");

    private static async Task<DatabaseSnapshot> WaitForEventAsync(HttpClient client, Guid requestId)
    {
        var timeoutAt = DateTimeOffset.UtcNow.AddMinutes(3);
        while (DateTimeOffset.UtcNow < timeoutAt)
        {
            var snapshot = await ReadSnapshotAsync(client, requestId);
            if (snapshot.IntegrationEventCount == 1)
            {
                return snapshot;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        throw new TimeoutException("The analysis processor did not persist the expected V2 event.");
    }

    private sealed record DatabaseSnapshot(
        int RequestCount,
        int LetterCount,
        int IntegrationEventCount,
        Guid? EventId,
        int? PayloadBytes);
}
