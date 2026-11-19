using System.Net;
using System.Net.Http;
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
}
