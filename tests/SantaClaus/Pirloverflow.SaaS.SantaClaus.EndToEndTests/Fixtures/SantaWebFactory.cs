using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.SantaClaus.Web.Components;

namespace Pirloverflow.SaaS.SantaClaus.EndToEndTests.Fixtures;

public sealed class SantaWebFactory : IAsyncDisposable
{
    public const string TestScheme = "SantaTest";
    private WebApplication? _application;
    private Uri? _baseAddress;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.AddServiceDefaults();
        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = TestScheme;
            options.DefaultChallengeScheme = TestScheme;
            options.DefaultForbidScheme = TestScheme;
            options.DefaultScheme = TestScheme;
        }).AddScheme<AuthenticationSchemeOptions, SantaTestAuthenticationHandler>(TestScheme, _ => { });
        builder.Services.AddAntiforgery();

        _application = builder.Build();
        _application.UseAuthentication();
        _application.UseAuthorization();
        _application.UseAntiforgery();
        _application.MapDefaultEndpoints();
        _application.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();

        await _application.StartAsync(cancellationToken);
        var addresses = _application.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?.Addresses;
        var address = addresses?.SingleOrDefault();
        if (!Uri.TryCreate(address, UriKind.Absolute, out _baseAddress))
        {
            throw new InvalidOperationException("The SantaClaus Kestrel test host did not publish an HTTP address.");
        }
    }

    public HttpClient CreateClient() =>
        new() { BaseAddress = _baseAddress ?? throw new InvalidOperationException("Start the Kestrel test host first.") };

    public async ValueTask DisposeAsync()
    {
        if (_application is not null)
        {
            await _application.DisposeAsync();
            _application = null;
        }
    }
}

public sealed class SantaTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new[]
        {
            new Claim("oid", "00000000-0000-0000-0000-000000000001"),
            new Claim("roles", "Santa.Read"),
            new Claim(ClaimTypes.Name, "Santa test user")
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name, ClaimTypes.Name, "roles");
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
