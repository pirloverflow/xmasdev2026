using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;
using Microsoft.Extensions.Options;

namespace Pirloverflow.SaaS.SantaClaus.Web.Security;

public sealed class SantaWebIdentityOptions
{
    public const string SectionName = "SantaClaus:WebIdentity";

    public string? TenantId { get; set; }

    public string? WebClientId { get; set; }

    public string? ApiClientId { get; set; }

    public string? ApiScope { get; set; }

    public string? CertificateThumbprint { get; set; }

    public string CertificateStorePath { get; set; } = "CurrentUser/My";
}

public sealed class SantaWebIdentityOptionsValidator : IValidateOptions<SantaWebIdentityOptions>
{
    public ValidateOptionsResult Validate(string? name, SantaWebIdentityOptions options)
    {
        var failures = new List<string>();
        if (!Guid.TryParse(options.TenantId, out _))
        {
            failures.Add("SantaClaus:WebIdentity:TenantId must be a GUID.");
        }

        if (!Guid.TryParse(options.WebClientId, out _))
        {
            failures.Add("SantaClaus:WebIdentity:WebClientId must be a GUID.");
        }

        if (!Guid.TryParse(options.ApiClientId, out _))
        {
            failures.Add("SantaClaus:WebIdentity:ApiClientId must be a GUID.");
        }

        if (string.IsNullOrWhiteSpace(options.ApiScope)
            || !options.ApiScope.EndsWith("/access_as_user", StringComparison.Ordinal))
        {
            failures.Add("SantaClaus:WebIdentity:ApiScope must be a fully qualified access_as_user scope.");
        }

        if (string.IsNullOrWhiteSpace(options.CertificateThumbprint)
            || options.CertificateThumbprint.Any(character => !Uri.IsHexDigit(character)))
        {
            failures.Add("SantaClaus:WebIdentity:CertificateThumbprint must contain only hexadecimal characters.");
        }

        if (options.CertificateStorePath is not ("CurrentUser/My" or "LocalMachine/My"))
        {
            failures.Add("SantaClaus:WebIdentity:CertificateStorePath must be CurrentUser/My or LocalMachine/My.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}

public static class SantaWebAuthentication
{
    public static IServiceCollection AddSantaWebAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<SantaWebIdentityOptions>, SantaWebIdentityOptionsValidator>();
        services.AddOptions<SantaWebIdentityOptions>()
            .Bind(configuration.GetSection(SantaWebIdentityOptions.SectionName))
            .ValidateOnStart();

        var identity = configuration.GetSection(SantaWebIdentityOptions.SectionName)
            .Get<SantaWebIdentityOptions>() ?? new SantaWebIdentityOptions();
        var validation = new SantaWebIdentityOptionsValidator().Validate(Options.DefaultName, identity);
        if (validation.Failed)
        {
            throw new InvalidOperationException(string.Join(" ", validation.Failures));
        }

        services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApp(options =>
            {
                options.Instance = "https://login.microsoftonline.com/";
                options.TenantId = identity.TenantId;
                options.ClientId = identity.WebClientId;
                options.ResponseType = "code";
                options.UsePkce = true;
                options.SaveTokens = false;
                options.ClientCertificates =
                [
                    CertificateDescription.FromStoreWithThumbprint(
                        identity.CertificateThumbprint!,
                        identity.CertificateStorePath.Split('/')[0] == "LocalMachine"
                            ? System.Security.Cryptography.X509Certificates.StoreLocation.LocalMachine
                            : System.Security.Cryptography.X509Certificates.StoreLocation.CurrentUser,
                        System.Security.Cryptography.X509Certificates.StoreName.My)
                ];
            })
            .EnableTokenAcquisitionToCallDownstreamApi([identity.ApiScope!])
            .AddInMemoryTokenCaches();

        services.Configure<CookieAuthenticationOptions>(
            CookieAuthenticationDefaults.AuthenticationScheme,
            options =>
            {
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            });
        services.AddAntiforgery(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.AddScoped<DelegatedApiTokenProvider>();
        return services;
    }
}
