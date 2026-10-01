using System.ComponentModel.DataAnnotations;

namespace CineMatch.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinSigningKeyBytes = 32;

    [Required] public string Issuer { get; set; } = "cinematch";
    [Required] public string Audience { get; set; } = "cinematch-web";

    /// <summary>HMAC-SHA256 key. Supplied via environment (<c>Jwt__SigningKey</c>); never committed.</summary>
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 120)] public int AccessTokenMinutes { get; set; } = 15;
    [Range(1, 180)] public int RefreshTokenDays { get; set; } = 30;
}
