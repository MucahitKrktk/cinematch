using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace CineMatch.Api.Infrastructure;

internal static class ClaimsPrincipalExtensions
{
    public static Guid? FindUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;

    public static Guid GetRequiredUserId(this ClaimsPrincipal principal) =>
        principal.FindUserId() ?? throw new InvalidOperationException("Authenticated user has no subject claim.");
}
