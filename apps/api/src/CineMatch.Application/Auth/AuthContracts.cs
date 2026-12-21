using CineMatch.Domain.Users;

namespace CineMatch.Application.Auth;

public sealed record RegisterRequest(string Email, string DisplayName, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record UserDto(Guid Id, string Email, string DisplayName, bool OnboardingCompleted, bool IsModerator = false)
{
    public static UserDto From(User user) => new(user.Id, user.Email, user.DisplayName, user.HasCompletedOnboarding, user.IsModerator);
}

/// <summary>Response body. The refresh token is deliberately absent: the API layer delivers it as an httpOnly cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAtUtc, UserDto User);

public sealed record IssuedRefreshToken(string Value, DateTime ExpiresAtUtc);

public sealed record AuthResult(AuthResponse Response, IssuedRefreshToken RefreshToken);
