using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Security;

public static class SantaAuthorization
{
    public const string ReadPolicy = "Santa.Read";
    public const string ReviewPolicy = "Santa.Review";
    public const string DecidePolicy = "Santa.Decide";
    public const string SupportPolicy = "Santa.Support";

    private static readonly string[] ReadRoles =
    [
        "Santa.Read",
        "Santa.Review",
        "Santa.Decide",
        "Santa.Support"
    ];

    public static IServiceCollection AddSantaAuthorization(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var tenantId = RequiredGuid(configuration["SantaClaus:Identity:TenantId"], "SantaClaus:Identity:TenantId");
        var apiClientId = RequiredGuid(configuration["SantaClaus:Identity:ApiClientId"], "SantaClaus:Identity:ApiClientId");
        var authority = $"https://login.microsoftonline.com/{tenantId:D}/v2.0";

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = apiClientId.ToString("D");
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = authority,
                    ValidateAudience = true,
                    ValidAudience = apiClientId.ToString("D"),
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    NameClaimType = "name",
                    RoleClaimType = "roles"
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        var principal = context.Principal;
                        var tokenTenant = principal?.FindFirstValue("tid");
                        var scopes = principal?.FindFirstValue("scp")?
                            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            ?? [];
                        var actorId = principal?.FindFirstValue("oid");

                        if (!Guid.TryParse(tokenTenant, out var validatedTenant)
                            || validatedTenant != tenantId
                            || !scopes.Contains("access_as_user", StringComparer.Ordinal)
                            || !Guid.TryParse(actorId, out _))
                        {
                            context.Fail("The access token is not a valid delegated SantaClaus API token.");
                        }

                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())
            .AddPolicy(ReadPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => ReadRoles.Any(context.User.IsInRole)))
            .AddPolicy(ReviewPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole("Santa.Review"))
            .AddPolicy(DecidePolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole("Santa.Decide"))
            .AddPolicy(SupportPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole("Santa.Support"));

        return services;
    }

    public static Guid GetActorId(this ClaimsPrincipal principal)
    {
        var actorId = principal.FindFirstValue("oid");
        if (!Guid.TryParse(actorId, out var parsedActorId))
        {
            throw new InvalidOperationException("The authenticated principal has no valid actor object ID.");
        }

        return parsedActorId;
    }

    private static Guid RequiredGuid(string? value, string setting)
    {
        if (!Guid.TryParse(value, out var parsed))
        {
            throw new InvalidOperationException($"{setting} must be a GUID.");
        }

        return parsed;
    }
}
