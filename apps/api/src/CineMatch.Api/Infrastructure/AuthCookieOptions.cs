namespace CineMatch.Api.Infrastructure;

public sealed class AuthCookieOptions
{
    public const string SectionName = "AuthCookie";

    public string Name { get; set; } = "cinematch_rt";

    /// <summary>Scoped to the auth endpoints so the refresh token is never sent with other API calls.</summary>
    public string Path { get; set; } = "/api/v1/auth";

    /// <summary>Must stay true outside local http development.</summary>
    public bool Secure { get; set; } = true;

    /// <summary>Strict: the SPA and API share an origin (reverse proxy), so cross-site requests never carry the cookie.</summary>
    public SameSiteMode SameSite { get; set; } = SameSiteMode.Strict;
}
