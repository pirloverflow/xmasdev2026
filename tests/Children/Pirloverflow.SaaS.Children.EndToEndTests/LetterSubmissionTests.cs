using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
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
            await click;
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

        using (var enabled = await probe.PostAsync("/test/fail-event-insert", content: null))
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
            using var disabled = await probe.DeleteAsync("/test/fail-event-insert");
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Riprendi invio" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new() { Name = "Invio registrato" })
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var firstSnapshot = await ReadSnapshotAsync(probe, requestId);
        Assert.Equal(1, firstSnapshot.RequestCount);
        Assert.Equal(1, firstSnapshot.LetterCount);
        Assert.Equal(1, firstSnapshot.EventCount);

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
        var secondSnapshot = await ReadSnapshotAsync(probe, newRequestId);
        Assert.Equal(1, secondSnapshot.RequestCount);
        Assert.Equal(1, secondSnapshot.LetterCount);
        Assert.Equal(1, secondSnapshot.EventCount);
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

    private static async Task<SubmissionSnapshot> ReadSnapshotAsync(HttpClient client, Guid requestId) =>
        await client.GetFromJsonAsync<SubmissionSnapshot>($"/snapshot/{requestId:D}")
        ?? throw new InvalidOperationException("The database probe returned an empty response.");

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

    private sealed record SubmissionSnapshot(
        Guid RequestId,
        int RequestCount,
        int LetterCount,
        int EventCount);
}
