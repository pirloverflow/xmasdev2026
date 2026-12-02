using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.IntegrationTests;

[Collection(AspireFixtureCollection.Name)]
public sealed class SubmissionPersistenceTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task Http_submission_replays_after_webapi_restart_with_one_registration_and_terminal_job()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();
        var payload = new ExpectedPayload(
            "Bambino Demo",
            "bambino@example.invalid",
            "Caro Babbo Natale, ti auguro un buon Natale.");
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

        var beforeRestart = await WaitForDiscardedSnapshotAsync(probe, requestId);
        AssertRegisteredSnapshot(beforeRestart, requestId, letterId, payload, submittedAtUtc);

        await fixture.RestartAsync();
        using var restartedApi = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var restartedProbe = CreateLocalClient(fixture.DatabaseProbeUri);
        using var afterRestart = await SubmitAsync(restartedApi, requestId, request);
        Assert.Equal(HttpStatusCode.OK, afterRestart.StatusCode);
        Assert.Null(afterRestart.Headers.Location);
        Assert.Equal(firstBody, await afterRestart.Content.ReadAsStringAsync());

        var afterRestartSnapshot = await WaitForDiscardedSnapshotAsync(restartedProbe, requestId);
        AssertRegisteredSnapshot(afterRestartSnapshot, requestId, letterId, payload, submittedAtUtc);
    }

    [Fact]
    public async Task Projection_failure_does_not_prevent_durable_confirmation_and_is_recovered()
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

        using (var enabled = await probe.PostAsync("/test/fail-projection-domain-event-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        try
        {
            using var response = await SubmitAsync(api, requestId, payload);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var receipt = await response.Content.ReadAsStringAsync();

            var beforeHandoff = await ReadSnapshotAsync(probe, requestId);
            Assert.Equal(0, beforeHandoff.RequestCount);
            Assert.Equal(0, beforeHandoff.LetterCount);
            Assert.Equal(0, beforeHandoff.DomainEventCount);
            Assert.Equal(0, beforeHandoff.AnalysisJobCount);
            Assert.Equal(1, beforeHandoff.EventStoreCount);

            using var replay = await SubmitAsync(api, requestId, payload);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(receipt, await replay.Content.ReadAsStringAsync());

            await fixture.RestartAsync();
            using var restartedApi = CreateLocalClient(fixture.ChildrenWebApiUri);
            using var restartedReplay = await SubmitAsync(restartedApi, requestId, payload);
            Assert.Equal(HttpStatusCode.OK, restartedReplay.StatusCode);
            Assert.Equal(receipt, await restartedReplay.Content.ReadAsStringAsync());

            var afterRestart = await ReadSnapshotAsync(probe, requestId);
            Assert.Equal(0, afterRestart.RequestCount);
            Assert.Equal(1, afterRestart.EventStoreCount);
        }
        finally
        {
            using var disabled = await probe.DeleteAsync("/test/fail-projection-domain-event-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        var recovered = await WaitForDiscardedSnapshotAsync(probe, requestId);
        Assert.Equal(1, recovered.EventStoreCount);
        Assert.Equal(1, recovered.RequestCount);
        Assert.Equal(1, recovered.LetterCount);
        Assert.Equal(1, recovered.DomainEventCount);
        Assert.Equal(1, recovered.AnalysisJobCount);
    }

    [Fact]
    public async Task Failed_authoritative_event_insert_does_not_confirm_or_create_projections()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();

        using (var enabled = await probe.PostAsync("/test/fail-event-store-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        try
        {
            using var response = await SubmitAsync(api, requestId, new
            {
                childName = "Bambino Rollback",
                childEmail = "rollback@example.invalid",
                text = "Il fatto autorevole deve essere annullato."
            });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        finally
        {
            using var disabled = await probe.DeleteAsync("/test/fail-event-store-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        var snapshot = await ReadSnapshotAsync(probe, requestId);
        Assert.Equal(0, snapshot.EventStoreCount);
        Assert.Equal(0, snapshot.RequestCount);
        Assert.Equal(0, snapshot.LetterCount);
        Assert.Equal(0, snapshot.DomainEventCount);
        Assert.Equal(0, snapshot.AnalysisJobCount);
    }

    [Fact]
    public async Task Position_failure_after_authoritative_commit_confirms_and_replays_the_candidate()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();
        var payload = new
        {
            childName = "Bambino Commit",
            childEmail = "commit@example.invalid",
            text = "Il fatto e' durevole anche se fallisce l'avanzamento posizione."
        };

        using (var enabled = await probe.PostAsync("/test/fail-event-store-position-advance", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        string receipt;
        try
        {
            using var response = await SubmitAsync(api, requestId, payload);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            receipt = await response.Content.ReadAsStringAsync();

            var snapshot = await ReadSnapshotAsync(probe, requestId);
            Assert.Equal(1, snapshot.EventStoreCount);

            using var replay = await SubmitAsync(api, requestId, payload);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(receipt, await replay.Content.ReadAsStringAsync());
        }
        finally
        {
            using var disabled = await probe.DeleteAsync("/test/fail-event-store-position-advance");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        var recovered = await WaitForDiscardedSnapshotAsync(probe, requestId);
        Assert.Equal(1, recovered.EventStoreCount);
        Assert.Equal(1, recovered.AnalysisJobCount);
    }

    [Fact]
    public async Task Concurrent_retries_create_one_registration_without_an_integration_event()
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

            var snapshot = await WaitForDiscardedSnapshotAsync(probe, requestId);
            Assert.Equal(1, snapshot.RequestCount);
            Assert.Equal(1, snapshot.LetterCount);
            Assert.Equal(0, snapshot.IntegrationEventCount);
            Assert.Equal(1, snapshot.DomainEventCount);
            Assert.Equal(1, snapshot.AnalysisJobCount);
            Assert.Equal(1, snapshot.EventStoreCount);
            Assert.Equal("Discarded", snapshot.AnalysisState);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Concurrent_different_bodies_with_one_request_key_keep_only_the_winning_registration()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();
        var firstPayload = new
        {
            childName = "Bambino Vincitore A",
            childEmail = "winner-a@example.invalid",
            text = "Prima richiesta concorrente."
        };
        var secondPayload = new
        {
            childName = "Bambino Vincitore B",
            childEmail = "winner-b@example.invalid",
            text = "Seconda richiesta concorrente."
        };

        var responses = await Task.WhenAll(
            SubmitAsync(api, requestId, firstPayload),
            SubmitAsync(api, requestId, secondPayload));
        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);

            var snapshot = await ReadSnapshotAsync(probe, requestId);
            Assert.Equal(1, snapshot.EventStoreCount);
            Assert.Equal(1, snapshot.RequestCount);
            Assert.Equal(1, snapshot.LetterCount);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Same_request_key_with_different_originals_conflicts_without_extra_rows()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var requestId = Guid.NewGuid();

        using var first = await SubmitAsync(api, requestId, new
        {
            childName = "Bambino Originale",
            childEmail = "original@example.invalid",
            text = "Testo originale."
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var conflict = await SubmitAsync(api, requestId, new
        {
            childName = "Bambino Modificato",
            childEmail = "modified@example.invalid",
            text = "Testo differente."
        });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        var snapshot = await ReadSnapshotAsync(probe, requestId);
        Assert.Equal(1, snapshot.RequestCount);
        Assert.Equal(1, snapshot.LetterCount);
        Assert.Equal(1, snapshot.DomainEventCount);
        Assert.Equal(1, snapshot.AnalysisJobCount);
        Assert.Equal(0, snapshot.IntegrationEventCount);
    }

    [Fact]
    public async Task Same_originals_with_new_request_key_create_distinct_registrations()
    {
        using var api = CreateLocalClient(fixture.ChildrenWebApiUri);
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        var payload = new
        {
            childName = "Bambino Repeated",
            childEmail = "repeated@example.invalid",
            text = "Testo identico con una nuova chiave."
        };
        var firstRequestId = Guid.NewGuid();
        var secondRequestId = Guid.NewGuid();

        using var first = await SubmitAsync(api, firstRequestId, payload);
        using var second = await SubmitAsync(api, secondRequestId, payload);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var firstSnapshot = await ReadSnapshotAsync(probe, firstRequestId);
        var secondSnapshot = await ReadSnapshotAsync(probe, secondRequestId);
        Assert.NotEqual(firstSnapshot.LetterId, secondSnapshot.LetterId);
        Assert.NotEqual(firstSnapshot.DomainEventId, secondSnapshot.DomainEventId);
        Assert.Equal(1, firstSnapshot.AnalysisJobCount);
        Assert.Equal(1, secondSnapshot.AnalysisJobCount);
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
        Assert.Equal(0, snapshot.IntegrationEventCount);
        Assert.Equal(1, snapshot.DomainEventCount);
        Assert.Equal(1, snapshot.AnalysisJobCount);
        Assert.Equal(1, snapshot.EventStoreCount);
        Assert.Equal(letterId, snapshot.LetterId);
        Assert.Equal(payload.ChildName, snapshot.ChildName);
        Assert.Equal(payload.ChildEmail, snapshot.ChildEmail);
        Assert.Equal(payload.Text, snapshot.OriginalText);
        Assert.Equal(submittedAtUtc, snapshot.SubmittedAtUtc);
        Assert.NotNull(snapshot.DomainEventId);
        Assert.NotEqual(Guid.Empty, snapshot.PlannedIntegrationEventId);
        Assert.Equal("Discarded", snapshot.AnalysisState);
        Assert.Equal(64, snapshot.RequestBodyHash?.Length ?? 0);
        Assert.StartsWith("17.", snapshot.SqlServerVersion);
        Assert.Contains(snapshot.AppliedMigrations, migration => migration.Contains("ChildrenV1Baseline", StringComparison.Ordinal));
        Assert.Contains("dbo.ChildrenLetters", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenSubmissionRequests", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenIntegrationEvents", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenDomainEvents", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenEventStore", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenEventStorePosition", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenLetterAnalysisJobs", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenOutboxDeliveries", snapshot.TableSchemas);
        Assert.Contains("dbo.ChildrenEfMigrationsHistory", snapshot.TableSchemas);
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

    private static async Task<DatabaseSnapshot> WaitForDiscardedSnapshotAsync(HttpClient client, Guid requestId)
    {
        var timeoutAt = DateTimeOffset.UtcNow.AddMinutes(2);
        while (DateTimeOffset.UtcNow < timeoutAt)
        {
            var snapshot = await ReadSnapshotAsync(client, requestId);
            if (snapshot.AnalysisState == "Discarded")
            {
                return snapshot;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        throw new TimeoutException("The deterministic no-wish analysis did not reach Discarded.");
    }

    private sealed record ExpectedPayload(string ChildName, string ChildEmail, string Text);

    private sealed record DatabaseSnapshot(
        Guid RequestId,
        int RequestCount,
        int LetterCount,
        int IntegrationEventCount,
        int DomainEventCount,
        int AnalysisJobCount,
        int EventStoreCount,
        Guid? LetterId,
        string? ChildName,
        string? ChildEmail,
        string? OriginalText,
        Guid? EventId,
        Guid? DomainEventId,
        Guid? PlannedIntegrationEventId,
        string? AnalysisState,
        string? RequestBodyHash,
        DateTimeOffset? SubmittedAtUtc,
        int? PayloadBytes,
        string[] AppliedMigrations,
        string SqlServerVersion,
        string[] TableSchemas);
}
