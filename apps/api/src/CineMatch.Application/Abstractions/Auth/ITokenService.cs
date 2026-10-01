using CineMatch.Domain.Users;

namespace CineMatch.Application.Abstractions.Auth;

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface ITokenService
{
    TimeSpan RefreshTokenLifetime { get; }

    AccessToken CreateAccessToken(User user);

    /// <summary>Returns a cryptographically random opaque token; only its hash is persisted.</summary>
    string CreateRefreshToken();

    string HashRefreshToken(string refreshToken);
}
