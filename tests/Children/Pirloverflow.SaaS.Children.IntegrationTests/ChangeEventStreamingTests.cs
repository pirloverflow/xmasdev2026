using System.Net;
using System.Net.Http.Json;
using System.Text;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.IntegrationEvents;
using Pirloverflow.SaaS.Children.IntegrationTests.Messaging;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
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
            text = "Contenuto sintetico con Unicode: pupazzo di neve."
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

        var snapshot = await ReadSnapshotAsync(database, requestId);
        Assert.Equal(1, snapshot.RequestCount);
        Assert.Equal(1, snapshot.LetterCount);
        Assert.Equal(1, snapshot.EventCount);
        var eventId = Assert.IsType<Guid>(snapshot.EventId);

        var received = await ces.ReadNextAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(eventId, received.EventId);
        Assert.Equal(firstReceipt.LetterId, received.LetterId);
        Assert.Equal(requestId, received.RequestId);
        Assert.Equal(firstReceipt.SubmittedAt, received.OccurredAtUtc);
        Assert.Equal(
            SerializePayload(
                eventId,
                firstReceipt,
                request.childName,
                request.childEmail,
                request.text),
            received.PayloadJson);
        Assert.Equal(1, ces.DeliveryCount);
        Assert.Equal(1, ces.UniqueEventCount);
        await Assert.ThrowsAsync<TimeoutException>(() => ces.ReadNextAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(1, ces.DeliveryCount);
    }

    [Theory]
    [InlineData(65537, false)]
    [InlineData(131072, true)]
    public async Task CES_preserves_large_application_payload_without_truncation(
        int payloadBytes,
        bool includeUnicodeAndEscaping)
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var database = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var ces = await StartProbeAsync();
        var requestId = Guid.NewGuid();
        const string childName = "Bambino Payload";
        const string childEmail = "payload@example.invalid";
        var text = CreateTextWithPayloadSize(payloadBytes, includeUnicodeAndEscaping);
        var request = new { childName, childEmail, text };

        using var response = await SubmitAsync(api, requestId, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<SubmissionReceipt>()
            ?? throw new InvalidOperationException("The response did not contain a submission receipt.");
        var snapshot = await ReadSnapshotAsync(database, requestId);
        Assert.Equal(1, snapshot.EventCount);
        Assert.Equal(payloadBytes, snapshot.PayloadBytes);
        var eventId = Assert.IsType<Guid>(snapshot.EventId);

        var received = await ces.ReadNextAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(eventId, received.EventId);
        Assert.Equal(payloadBytes, Encoding.UTF8.GetByteCount(received.PayloadJson));
        Assert.Equal(
            SerializePayload(eventId, receipt, childName, childEmail, text),
            received.PayloadJson);
    }

    [Fact]
    public async Task Rolled_back_submission_does_not_reach_CES()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var database = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var ces = await StartProbeAsync();
        var requestId = Guid.NewGuid();

        using (var enabled = await database.PostAsync("/test/fail-event-insert", content: null))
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
            using var disabled = await database.DeleteAsync("/test/fail-event-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        var snapshot = await ReadSnapshotAsync(database, requestId);
        Assert.Equal(0, snapshot.RequestCount);
        Assert.Equal(0, snapshot.LetterCount);
        Assert.Equal(0, snapshot.EventCount);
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

    private static string CreateTextWithPayloadSize(int payloadBytes, bool includeUnicodeAndEscaping)
    {
        var serializer = new IntegrationEventSerializer();
        var initialText = includeUnicodeAndEscaping ? "雪🎄\n\"quoted\"\\path" : string.Empty;
        var template = new ChildrenLetterSubmittedV1(
            Guid.Empty,
            DateTimeOffset.UnixEpoch,
            Guid.Empty,
            Guid.Empty,
            new ChildrenLetterSubmittedData("Bambino Payload", "payload@example.invalid", initialText));
        var currentSize = serializer.Serialize(template).PayloadUtf8.Length;
        if (payloadBytes < currentSize)
        {
            throw new ArgumentOutOfRangeException(nameof(payloadBytes));
        }

        var text = initialText + new string('x', payloadBytes - currentSize);
        var expectedSize = serializer.Serialize(template with
        {
            Data = template.Data with { OriginalText = text }
        }).PayloadUtf8.Length;
        Assert.Equal(payloadBytes, expectedSize);
        return text;
    }

    private static string SerializePayload(
        Guid eventId,
        SubmissionReceipt receipt,
        string childName,
        string childEmail,
        string text) =>
        Encoding.UTF8.GetString(new IntegrationEventSerializer().Serialize(
            new ChildrenLetterSubmittedV1(
                eventId,
                receipt.SubmittedAt,
                receipt.LetterId,
                receipt.RequestId,
                new ChildrenLetterSubmittedData(childName, childEmail, text))).PayloadUtf8.Span);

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

    private sealed record DatabaseSnapshot(
        int RequestCount,
        int LetterCount,
        int EventCount,
        Guid? EventId,
        int? PayloadBytes);
}
