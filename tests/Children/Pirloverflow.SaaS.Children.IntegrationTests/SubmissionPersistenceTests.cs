using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class SubmissionPersistenceTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task Http_submission_replays_after_webapi_restart_with_three_correlated_rows()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();
        var payload = new ExpectedPayload(
            "Bambino Demo",
            "bambino@example.invalid",
            "Caro Babbo Natale, vorrei un trenino immaginario.");
        var request = new
        {
            childName = payload.ChildName,
            childEmail = payload.ChildEmail,
            text = payload.Text
        };

        using var first = await SubmitAsync(api, requestId, request);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Null(first.Headers.Location);
        var firstBody = await first.Content.ReadAsStringAsync();
        using var firstJson = JsonDocument.Parse(firstBody);
        var letterId = firstJson.RootElement.GetProperty("letterId").GetGuid();
        Assert.Equal(requestId, firstJson.RootElement.GetProperty("requestId").GetGuid());
        var submittedAtUtc = firstJson.RootElement.GetProperty("submittedAt").GetDateTimeOffset();

        using var replay = await SubmitAsync(api, requestId, request);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Null(replay.Headers.Location);
        Assert.Equal(firstBody, await replay.Content.ReadAsStringAsync());

        var beforeRestart = await ReadSnapshotAsync(probe, requestId);
        AssertRegisteredSnapshot(beforeRestart, requestId, letterId, payload, submittedAtUtc);

        await fixture.RestartAsync();
        using var restartedApi = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var restartedProbe = CreateLocalClient(fixture.DatabaseProbeUri);
        using var afterRestart = await SubmitAsync(restartedApi, requestId, request);
        Assert.Equal(HttpStatusCode.OK, afterRestart.StatusCode);
        Assert.Null(afterRestart.Headers.Location);
        Assert.Equal(firstBody, await afterRestart.Content.ReadAsStringAsync());

        var afterRestartSnapshot = await ReadSnapshotAsync(restartedProbe, requestId);
        AssertRegisteredSnapshot(afterRestartSnapshot, requestId, letterId, payload, submittedAtUtc);
    }

    [Fact]
    public async Task Failed_outbox_insert_rolls_back_letter_request_and_event()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();
        var payload = new
        {
            childName = "Bambino Rollback",
            childEmail = "rollback@example.invalid",
            text = "Questa letterina deve essere annullata."
        };

        using (var enabled = await probe.PostAsync("/test/fail-event-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        try
        {
            using var response = await SubmitAsync(api, requestId, payload);
            Assert.NotEqual(HttpStatusCode.Created, response.StatusCode);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            using var disabled = await probe.DeleteAsync("/test/fail-event-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        var snapshot = await ReadSnapshotAsync(probe, requestId);
        Assert.Equal(0, snapshot.RequestCount);
        Assert.Equal(0, snapshot.LetterCount);
        Assert.Equal(0, snapshot.EventCount);
    }

    [Fact]
    public async Task Concurrent_retries_create_one_letter_and_one_event_without_delivery_state()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();
        var payload = new
        {
            childName = "Bambino Concurrente",
            childEmail = "concurrent@example.invalid",
            text = "Richiesta sintetica concorrente."
        };

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 8)
                .Select(_ => SubmitAsync(api, requestId, payload)));
        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.All(responses, response => Assert.Null(response.Headers.Location));

            var bodies = await Task.WhenAll(responses.Select(response => response.Content.ReadAsStringAsync()));
            Assert.All(bodies, body => Assert.Equal(bodies[0], body));

            var snapshot = await ReadSnapshotAsync(probe, requestId);
            Assert.Equal(1, snapshot.RequestCount);
            Assert.Equal(1, snapshot.LetterCount);
            Assert.Equal(1, snapshot.EventCount);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    private static void AssertRegisteredSnapshot(
        DatabaseSnapshot snapshot,
        Guid requestId,
        Guid letterId,
        ExpectedPayload payload,
        DateTimeOffset submittedAtUtc)
    {
        Assert.Equal(requestId, snapshot.RequestId);
        Assert.Equal(1, snapshot.RequestCount);
        Assert.Equal(1, snapshot.LetterCount);
        Assert.Equal(1, snapshot.EventCount);
        Assert.Equal(letterId, snapshot.LetterId);
        Assert.Equal(payload.ChildName, snapshot.ChildName);
        Assert.Equal(payload.ChildEmail, snapshot.ChildEmail);
        Assert.Equal(payload.Text, snapshot.OriginalText);
        Assert.Equal(submittedAtUtc, snapshot.SubmittedAtUtc);
        Assert.NotNull(snapshot.EventId);
        Assert.True(snapshot.PayloadBytes > 0);
        Assert.StartsWith("17.", snapshot.SqlServerVersion);
        Assert.Contains(snapshot.AppliedMigrations, migration => migration.Contains("InitialChildren", StringComparison.Ordinal));
        Assert.Contains("dbo.ChildrenLetters", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenSubmissionRequests", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenIntegrationEvents", snapshot.TableSchemas);
        Assert.DoesNotContain("dbo.ChildrenOutboxDeliveries", snapshot.TableSchemas);
        Assert.Contains("dbo.__EFMigrationsHistory_Children", snapshot.TableSchemas);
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

    private sealed record ExpectedPayload(string ChildName, string ChildEmail, string Text);

    private sealed record DatabaseSnapshot(
        Guid RequestId,
        int RequestCount,
        int LetterCount,
        int EventCount,
        Guid? LetterId,
        string? ChildName,
        string? ChildEmail,
        string? OriginalText,
        Guid? EventId,
        DateTimeOffset? SubmittedAtUtc,
        int? PayloadBytes,
        string[] AppliedMigrations,
        string SqlServerVersion,
        string[] TableSchemas);
}
