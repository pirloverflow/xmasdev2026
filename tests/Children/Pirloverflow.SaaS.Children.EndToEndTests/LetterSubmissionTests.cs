using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;
using Pirloverflow.SaaS.Children.Testing;

namespace Pirloverflow.SaaS.Children.EndToEndTests;

public sealed class LetterSubmissionTests(AspireFixture fixture) : IClassFixture<AspireFixture>
{
    [Fact]
    public async Task Public_form_submits_through_webapi_and_disables_during_sending()
    {
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            IgnoreHTTPSErrors = true
        });

        var navigation = await page.GotoAsync(new Uri(fixture.ChildrenWebUri, "/letterina").AbsoluteUri);
        Assert.Equal((int)HttpStatusCode.OK, navigation?.Status);
        Assert.Contains("/letterina", page.Url, StringComparison.Ordinal);
        await page.GetByText("usa soltanto nomi, email e letterine inventati")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });

        await page.GetByLabel("Nome fittizio").FillAsync("Bambino Playwright");
        await page.GetByLabel("Email sintetica").FillAsync("playwright@example.invalid");
        await page.GetByLabel("Testo della letterina").FillAsync("Caro Babbo Natale, vorrei un razzo immaginario.");

        using (var slowTrigger = await probe.PostAsync("/test/slow-letter-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, slowTrigger.StatusCode);
        }

        try
        {
            var submit = page.Locator("button[type=submit]");
            var click = submit.ClickAsync();
            var timeout = DateTimeOffset.UtcNow.AddSeconds(5);
            var wasDisabled = false;
            while (DateTimeOffset.UtcNow < timeout)
            {
                if (await submit.IsDisabledAsync())
                {
                    wasDisabled = true;
                    break;
                }

                await Task.Delay(50);
            }

            Assert.True(wasDisabled, "The submit button must be disabled while the request is sending.");
            var requestId = await ReadPendingRequestIdAsync(page);
            await click;

            var snapshot = await WaitForAnalysisAsync(probe, requestId);
            Assert.Equal(1, snapshot.RequestCount);
            Assert.Equal(1, snapshot.LetterCount);
            Assert.Equal("Completed", snapshot.AnalysisState);
            Assert.Equal(1, snapshot.IntegrationEventCount);
        }
        finally
        {
            using var removedTrigger = await probe.DeleteAsync("/test/slow-letter-insert");
            Assert.Equal(HttpStatusCode.NoContent, removedTrigger.StatusCode);
        }

        await page.GetByRole(AriaRole.Heading, new() { Name = "Invio registrato" })
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var confirmation = await page.Locator(".submission-confirmed").InnerTextAsync();
        Assert.Contains("Riferimento:", confirmation, StringComparison.Ordinal);
        Assert.Contains("non significa approvazione o produzione", confirmation, StringComparison.Ordinal);
        Assert.DoesNotContain("login", page.Url, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Pending_submission_survives_refresh_and_new_submission_uses_a_new_request_id()
    {
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { IgnoreHTTPSErrors = true });
        await page.GotoAsync(new Uri(fixture.ChildrenWebUri, "/letterina").AbsoluteUri);
        await page.GetByLabel("Nome fittizio").FillAsync("Bambino Retry");
        await page.GetByLabel("Email sintetica").FillAsync("retry@example.invalid");
        await page.GetByLabel("Testo della letterina").FillAsync("Richiesta conservata dopo il refresh.");

        using (var enabled = await probe.PostAsync("/test/fail-domain-event-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        Guid requestId;
        try
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Invia letterina" }).ClickAsync();
            await page.Locator(".submission-error")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            requestId = await ReadPendingRequestIdAsync(page);

            await page.ReloadAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Riprendi invio" })
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            Assert.Equal(requestId, await ReadPendingRequestIdAsync(page));
            Assert.Equal("Bambino Retry", await page.GetByLabel("Nome fittizio").InputValueAsync());
        }
        finally
        {
            using var disabled = await probe.DeleteAsync("/test/fail-domain-event-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Riprendi invio" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new() { Name = "Invio registrato" })
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var firstSnapshot = await WaitForAnalysisAsync(probe, requestId);
        Assert.Equal(1, firstSnapshot.RequestCount);
        Assert.Equal(1, firstSnapshot.LetterCount);
        Assert.Equal("Discarded", firstSnapshot.AnalysisState);
        Assert.Equal(0, firstSnapshot.IntegrationEventCount);

        await page.GetByRole(AriaRole.Button, new() { Name = "Nuova letterina" }).ClickAsync();
        await page.GetByLabel("Nome fittizio").FillAsync("Bambino Nuovo");
        await page.GetByLabel("Email sintetica").FillAsync("nuovo@example.invalid");
        await page.GetByLabel("Testo della letterina").FillAsync("Una richiesta distinta.");

        using (var enabled = await probe.PostAsync("/test/slow-letter-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        var submit = page.GetByRole(AriaRole.Button, new() { Name = "Invia letterina" });
        var click = submit.ClickAsync();
        var newRequestId = Guid.Empty;
        try
        {
            var timeout = DateTimeOffset.UtcNow.AddSeconds(5);
            while (DateTimeOffset.UtcNow < timeout && !await submit.IsDisabledAsync())
            {
                await Task.Delay(50);
            }

            Assert.True(await submit.IsDisabledAsync(), "The submit button must be disabled while the new request is sending.");
            newRequestId = await ReadPendingRequestIdAsync(page);
            Assert.NotEqual(requestId, newRequestId);
            await click;
        }
        finally
        {
            using var disabled = await probe.DeleteAsync("/test/slow-letter-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        await page.GetByRole(AriaRole.Heading, new() { Name = "Invio registrato" })
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        Assert.NotEqual(requestId, newRequestId);
        var secondSnapshot = await WaitForAnalysisAsync(probe, newRequestId);
        Assert.Equal(1, secondSnapshot.RequestCount);
        Assert.Equal(1, secondSnapshot.LetterCount);
        Assert.Equal("Discarded", secondSnapshot.AnalysisState);
        Assert.Equal(0, secondSnapshot.IntegrationEventCount);
    }

    [LiveChildrenStreamingFact]
    public async Task Browser_positive_submission_reaches_the_target_as_the_same_v2_event()
    {
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var target = await ApplicationV2Probe.StartAsync(
            RequiredSetting("CHILDREN_TEST_TARGET_EVENTHUBS_CONNECTION_STRING"));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { IgnoreHTTPSErrors = true });
        await OpenLetterFormAsync(page, fixture.ChildrenWebUri);
        var requestId = await SubmitAndCaptureRequestIdAsync(
            page,
            probe,
            "Bambino browser positivo",
            "browser-positive@example.invalid",
            "Caro Babbo Natale, vorrei un trenino immaginario.");
        await page.GetByRole(AriaRole.Heading, new() { Name = "Invio registrato" })
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });

        var snapshot = await WaitForAnalysisAsync(probe, requestId);
        Assert.Equal("Completed", snapshot.AnalysisState);
        Assert.Equal(1, snapshot.IntegrationEventCount);

        var payload = await target.ReadNextAsync(TimeSpan.FromMinutes(3));
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        var data = root.GetProperty("data");
        Assert.Equal("children.letter-submitted.v2", root.GetProperty("type").GetString());
        Assert.Equal(snapshot.LetterId, root.GetProperty("correlationid").GetGuid());
        Assert.Equal(requestId, root.GetProperty("causationid").GetGuid());
        Assert.Equal("Bambino browser positivo", data.GetProperty("childName").GetString());
        Assert.Equal("Caro Babbo Natale, vorrei un trenino immaginario.", data.GetProperty("originalText").GetString());
        Assert.NotEmpty(data.GetProperty("wishes").EnumerateArray());
    }

    [LiveChildrenStreamingFact]
    public async Task Browser_no_wish_submission_is_discarded_without_a_target_event()
    {
        using var probe = CreateLocalClient(fixture.DatabaseProbeUri);
        await using var target = await ApplicationV2Probe.StartAsync(
            RequiredSetting("CHILDREN_TEST_TARGET_EVENTHUBS_CONNECTION_STRING"));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { IgnoreHTTPSErrors = true });
        await OpenLetterFormAsync(page, fixture.ChildrenWebUri);
        var requestId = await SubmitAndCaptureRequestIdAsync(
            page,
            probe,
            "Bambino senza desideri",
            "browser-empty@example.invalid",
            "Ti auguro un buon Natale.");
        await page.GetByRole(AriaRole.Heading, new() { Name = "Invio registrato" })
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });

        var snapshot = await WaitForAnalysisAsync(probe, requestId);
        Assert.Equal("Discarded", snapshot.AnalysisState);
        Assert.Equal(0, snapshot.IntegrationEventCount);
        await Assert.ThrowsAsync<TimeoutException>(
            () => target.ReadNextAsync(TimeSpan.FromSeconds(5)));
    }

    private static async Task<Guid> ReadPendingRequestIdAsync(IPage page)
    {
        var value = await page.EvaluateAsync<string?>(
            """
            () => {
                const serialized = sessionStorage.getItem('children.pending-submission.v1');
                return serialized === null ? null : JSON.parse(serialized).requestId;
            }
            """);
        return Guid.Parse(Assert.IsType<string>(value));
    }

    private static async Task OpenLetterFormAsync(IPage page, Uri webUri)
    {
        var navigation = await page.GotoAsync(new Uri(webUri, "/letterina").AbsoluteUri);
        Assert.Equal((int)HttpStatusCode.OK, navigation?.Status);
        await page.GetByLabel("Nome fittizio").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    private static async Task<Guid> SubmitAndCaptureRequestIdAsync(
        IPage page,
        HttpClient probe,
        string childName,
        string childEmail,
        string text)
    {
        await page.GetByLabel("Nome fittizio").FillAsync(childName);
        await page.GetByLabel("Email sintetica").FillAsync(childEmail);
        await page.GetByLabel("Testo della letterina").FillAsync(text);
        using (var enabled = await probe.PostAsync("/test/slow-letter-insert", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        }

        try
        {
            var submit = page.GetByRole(AriaRole.Button, new() { Name = "Invia letterina" });
            var click = submit.ClickAsync();
            var timeout = DateTimeOffset.UtcNow.AddSeconds(5);
            while (DateTimeOffset.UtcNow < timeout && !await submit.IsDisabledAsync())
            {
                await Task.Delay(50);
            }

            Assert.True(await submit.IsDisabledAsync(), "The submit button must be disabled while the request is sending.");
            var requestId = await ReadPendingRequestIdAsync(page);
            await click;
            return requestId;
        }
        finally
        {
            using var disabled = await probe.DeleteAsync("/test/slow-letter-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }
    }

    private static async Task<SubmissionSnapshot> WaitForAnalysisAsync(HttpClient client, Guid requestId)
    {
        var timeoutAt = DateTimeOffset.UtcNow.AddMinutes(2);
        while (DateTimeOffset.UtcNow < timeoutAt)
        {
            var snapshot = await client.GetFromJsonAsync<SubmissionSnapshot>($"/snapshot/{requestId:D}")
                ?? throw new InvalidOperationException("The database probe returned an empty response.");
            if (snapshot.AnalysisState is "Completed" or "Discarded" or "Blocked")
            {
                return snapshot;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        throw new TimeoutException("The deterministic analysis did not reach a terminal state.");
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
            : throw new InvalidOperationException($"The live browser streaming gate requires '{name}'.");

    private sealed record SubmissionSnapshot(
        Guid RequestId,
        int RequestCount,
        int LetterCount,
        int IntegrationEventCount,
        string? AnalysisState,
        Guid? LetterId);
}
