using CineMatch.Application.Auth;
using Microsoft.Extensions.Options;

namespace CineMatch.Api.Infrastructure;

/// <summary>Transports the refresh token exclusively through an httpOnly cookie.</summary>
public sealed class RefreshTokenCookie(IOptions<AuthCookieOptions> options)
{
    private readonly AuthCookieOptions _options = options.Value;

    public string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(_options.Name, out var value) ? value : null;

    public void Write(HttpResponse response, IssuedRefreshToken token) =>
        response.Cookies.Append(_options.Name, token.Value, CreateOptions(token.ExpiresAtUtc));

    public void Clear(HttpResponse response) =>
        response.Cookies.Delete(_options.Name, CreateOptions(expires: null));

    private CookieOptions CreateOptions(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = _options.Secure,
        SameSite = _options.SameSite,
        Path = _options.Path,
        Expires = expires,
        IsEssential = true,
    };
}
