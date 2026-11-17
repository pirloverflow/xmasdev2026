using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace Pirloverflow.SaaS.SantaClaus.Web.Security;

public sealed class DelegatedApiTokenProvider(
    ITokenAcquisition tokenAcquisition,
    IOptions<SantaWebIdentityOptions> options)
{
    public Task<string> GetAccessTokenAsync(ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.Identity?.IsAuthenticated != true)
        {
            throw new InvalidOperationException("A signed-in user is required to acquire a delegated API token.");
        }

        return tokenAcquisition.GetAccessTokenForUserAsync(
            [options.Value.ApiScope!],
            user: user);
    }
}
