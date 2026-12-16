using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ClinicScheduling.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The caller's user id, taken from the JWT "sub" claim — never from the request body.</summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
                  ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(sub, out var id)
            ? id
            : throw new InvalidOperationException("Authenticated principal has no valid subject claim.");
    }
}
