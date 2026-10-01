using CineMatch.Api.Infrastructure;
using CineMatch.Application.Account;
using CineMatch.Application.Auth;
using CineMatch.Application.Common.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CineMatch.Api.Controllers;

/// <summary>
/// Access tokens are returned in the body (kept in memory by the client);
/// refresh tokens only ever travel in the httpOnly cookie.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IAuthService authService, IAccountService accountService, IPasswordResetService passwordReset, RefreshTokenCookie refreshCookie) : ControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting(AuthRateLimitOptions.CredentialsPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<AuthResponse> Register(RegisterRequest request, CancellationToken cancellationToken) =>
        Issue(await authService.RegisterAsync(request, cancellationToken));

    [HttpPost("login")]
    [EnableRateLimiting(AuthRateLimitOptions.CredentialsPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<AuthResponse> Login(LoginRequest request, CancellationToken cancellationToken) =>
        Issue(await authService.LoginAsync(request, cancellationToken));

    /// <summary>Rotates the refresh cookie and returns a new access token. Also used to restore a session on page load.</summary>
    [HttpPost("refresh")]
    [EnableRateLimiting(AuthRateLimitOptions.RefreshPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken)
    {
        try
        {
            return Issue(await authService.RefreshAsync(refreshCookie.Read(Request), cancellationToken));
        }
        catch (AuthenticationFailedException ex)
        {
            // Handled here (not by the global handler) so the stale cookie can be cleared on the same response.
            refreshCookie.Clear(Response);
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized", detail: ex.Message);
        }
    }

    [HttpPost("logout")]
    [EnableRateLimiting(AuthRateLimitOptions.RefreshPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(refreshCookie.Read(Request), cancellationToken);
        refreshCookie.Clear(Response);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<UserDto> Me(CancellationToken cancellationToken) =>
        authService.GetUserAsync(User.GetRequiredUserId(), cancellationToken);

    /// <summary>
    /// Always 202, whether or not the address has an account. If it does, a single-use link is e-mailed.
    /// </summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting(AuthRateLimitOptions.CredentialsPolicy)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await passwordReset.RequestAsync(request, cancellationToken);
        return Accepted();
    }

    /// <summary>Spends a reset link: sets the new password and ends every session. The user then signs in normally.</summary>
    [HttpPost("reset-password")]
    [EnableRateLimiting(AuthRateLimitOptions.CredentialsPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await passwordReset.ResetAsync(request, cancellationToken);
        refreshCookie.Clear(Response);
        return NoContent();
    }

    /// <summary>Changes the password; the caller's own session stays signed in, every other one ends.</summary>
    [Authorize]
    [HttpPut("password")]
    [EnableRateLimiting(AuthRateLimitOptions.CredentialsPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await accountService.ChangePasswordAsync(User.GetRequiredUserId(), refreshCookie.Read(Request), request, cancellationToken);
        return NoContent();
    }

    private AuthResponse Issue(AuthResult result)
    {
        refreshCookie.Write(Response, result.RefreshToken);
        return result.Response;
    }
}
