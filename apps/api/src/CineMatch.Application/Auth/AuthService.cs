using System.Security.Cryptography;
using System.Text;
using CineMatch.Application.Abstractions.Auth;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Domain.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.Auth;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);
    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Rotates <paramref name="refreshToken"/>. Throws <see cref="AuthenticationFailedException"/> when it is missing, expired or revoked.</summary>
    Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken);

    /// <summary>Revokes the session behind <paramref name="refreshToken"/>; unknown or missing tokens are ignored.</summary>
    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ILoginThrottleStore loginThrottles,
    TimeProvider timeProvider,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator,
    ILogger<AuthService> logger) : IAuthService
{
    private const int MaxRefreshTokenLength = 512;

    /// <summary>
    /// A token rotated this recently is being presented by a concurrent request (two tabs without Web Locks, a retry
    /// after a lost response) rather than by a thief; it gets a fresh session instead of a family-wide revocation.
    /// Older reuse is still treated as theft.
    /// </summary>
    public static readonly TimeSpan RotationGracePeriod = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Account-level brute-force limit, on top of the per-IP rate limit: failed sign-ins per account key within
    /// <see cref="FailedLoginWindow"/>, counted from any number of addresses. Unknown emails are throttled identically.
    /// </summary>
    public const int MaxFailedLogins = 10;
    public static readonly TimeSpan FailedLoginWindow = TimeSpan.FromMinutes(15);
    private const int ExpiredThrottlePurgeBatch = 50;

    /// <summary>Verified when the email is unknown, so response time does not reveal which addresses have accounts.</summary>
    private static string? s_timingEqualizerHash;

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        await registerValidator.ValidateAndThrowAsync(request, cancellationToken);

        var email = User.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            throw new ConflictException("An account with this email already exists.");

        var user = User.Create(email, request.DisplayName, passwordHasher.Hash(request.Password));
        user.RecordLogin(UtcNow);
        db.Users.Add(user);

        var (result, _) = IssueTokens(user);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} registered", user.Id);
        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        await loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        var email = User.NormalizeEmail(request.Email);
        var key = ThrottleKey(email);
        var now = UtcNow;
        var throttle = await db.LoginThrottles.AsNoTracking().FirstOrDefaultAsync(t => t.KeyHash == key, cancellationToken);
        if (throttle is not null && throttle.IsLocked(now, MaxFailedLogins, FailedLoginWindow))
            throw new TooManyAttemptsException(throttle.WindowStartedAtUtc + FailedLoginWindow - now);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        var hash = user?.PasswordHash ?? (s_timingEqualizerHash ??= passwordHasher.Hash(Guid.NewGuid().ToString("N")));
        if (!passwordHasher.Verify(hash, request.Password) || user is null)
        {
            await loginThrottles.RecordFailureAsync(key, now, FailedLoginWindow, cancellationToken);
            await loginThrottles.PurgeExpiredAsync(now, FailedLoginWindow, ExpiredThrottlePurgeBatch, cancellationToken);
            throw new AuthenticationFailedException();
        }

        // Only after the password matched: the state of an account is not something to probe for.
        if (user.SuspendedAtUtc is not null) throw new AccountSuspendedException();

        user.RecordLogin(UtcNow);
        var (result, _) = IssueTokens(user);
        await db.SaveChangesAsync(cancellationToken);
        if (throttle is not null) await loginThrottles.ClearAsync(key, cancellationToken);
        return result;
    }

    /// <summary>Presenting an already-rotated token is treated as theft: the whole token family is revoked.</summary>
    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        var token = await FindTokenAsync(refreshToken, cancellationToken)
            ?? throw new AuthenticationFailedException("Invalid refresh token.");

        var now = UtcNow;
        if (!token.IsActive(now))
        {
            if (token is { RevokedAtUtc: { } revokedAt, ReplacedByTokenId: not null } && now - revokedAt <= RotationGracePeriod && now < token.ExpiresAtUtc)
            {
                var concurrentUser = await db.Users.FirstOrDefaultAsync(u => u.Id == token.UserId && u.SuspendedAtUtc == null, cancellationToken)
                    ?? throw new AuthenticationFailedException("Invalid refresh token.");
                logger.LogInformation("Concurrent refresh for user {UserId} within the rotation grace period", token.UserId);
                var (concurrentResult, _) = IssueTokens(concurrentUser);
                await db.SaveChangesAsync(cancellationToken);
                return concurrentResult;
            }

            if (token.RevokedAtUtc is not null)
            {
                logger.LogWarning("Refresh token reuse detected for user {UserId}; revoking all sessions", token.UserId);
                await RevokeAllAsync(token.UserId, now, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
            throw new AuthenticationFailedException("Invalid refresh token.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == token.UserId && u.SuspendedAtUtc == null, cancellationToken)
            ?? throw new AuthenticationFailedException("Invalid refresh token.");

        var (result, replacement) = IssueTokens(user);
        token.Revoke(now, replacement.Id);
        await db.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        var token = await FindTokenAsync(refreshToken, cancellationToken);
        if (token is null) return;

        token.Revoke(UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserDto(u.Id, u.Email, u.DisplayName, u.OnboardingCompletedAtUtc != null, u.IsModerator))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("User", userId);

    internal static string ThrottleKey(string normalizedEmail) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedEmail)));

    /// <summary>Row-versioned read-modify-write: parallel attempts from many addresses are all counted.</summary>
    private Task<RefreshToken?> FindTokenAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken) || refreshToken.Length > MaxRefreshTokenLength)
            return Task.FromResult<RefreshToken?>(null);

        var hash = tokenService.HashRefreshToken(refreshToken);
        return db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    private (AuthResult Result, RefreshToken Entity) IssueTokens(User user)
    {
        var accessToken = tokenService.CreateAccessToken(user);
        var refreshValue = tokenService.CreateRefreshToken();
        var refreshToken = RefreshToken.Issue(
            user.Id, tokenService.HashRefreshToken(refreshValue), UtcNow, tokenService.RefreshTokenLifetime);
        db.RefreshTokens.Add(refreshToken);

        var result = new AuthResult(
            new AuthResponse(accessToken.Value, accessToken.ExpiresAtUtc, UserDto.From(user)),
            new IssuedRefreshToken(refreshValue, refreshToken.ExpiresAtUtc));
        return (result, refreshToken);
    }

    private async Task RevokeAllAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        var active = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null && t.ExpiresAtUtc > now)
            .ToListAsync(cancellationToken);
        foreach (var token in active) token.Revoke(now);
    }
}
