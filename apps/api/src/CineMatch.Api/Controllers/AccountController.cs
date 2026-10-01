using System.Text.Json;
using CineMatch.Api.Infrastructure;
using CineMatch.Application.Account;
using CineMatch.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CineMatch.Api.Controllers;

/// <summary>The signed-in member's own account: display name, deletion and a copy of their data. Never touches anyone else's.</summary>
[ApiController]
[Route("api/v1/users/me")]
[Authorize]
public sealed class AccountController(IAccountService account, RefreshTokenCookie refreshCookie) : ControllerBase
{
    [HttpPatch]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<UserDto> UpdateProfile(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        account.UpdateProfileAsync(User.GetRequiredUserId(), request, cancellationToken);

    /// <summary>Permanent. Requires the password; ends the session and clears the cookie.</summary>
    [HttpDelete]
    [EnableRateLimiting(AuthRateLimitOptions.CredentialsPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(DeleteAccountRequest request, CancellationToken cancellationToken)
    {
        await account.DeleteAsync(User.GetRequiredUserId(), request, cancellationToken);
        refreshCookie.Clear(Response);
        return NoContent();
    }

    /// <summary>The caller's data as a downloadable JSON file.</summary>
    [HttpGet("export")]
    [EnableRateLimiting(AuthRateLimitOptions.RefreshPolicy)]
    [ProducesResponseType<AccountExportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        var export = await account.ExportAsync(User.GetRequiredUserId(), cancellationToken);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.ContentDisposition = $"attachment; filename=\"cinematch-verilerim-{export.ExportedAtUtc:yyyyMMdd}.json\"";
        return new JsonResult(export, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
    }
}
