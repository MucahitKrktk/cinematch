using CineMatch.Application.Abstractions.Auth;
using CineMatch.Application.Abstractions.Email;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Auth;
using CineMatch.Domain.Users;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Application.Account;

public interface IPasswordResetService
{
    /// <summary>
    /// Always completes the same way, whether or not the address has an account: the caller (and so an attacker) cannot
    /// tell. Mail goes out through the outbox, so response time does not depend on the mail server either.
    /// </summary>
    Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Consumes a reset link. A missing, expired or already used token is one and the same validation error.</summary>
    Task ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
}

public sealed class PasswordResetService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ILoginThrottleStore loginThrottles,
    IEmailOutbox outbox,
    TimeProvider timeProvider,
    IOptions<AccountOptions> options,
    IValidator<ForgotPasswordRequest> forgotValidator,
    IValidator<ResetPasswordRequest> resetValidator,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    private readonly AccountOptions _options = options.Value;

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await forgotValidator.ValidateAndThrowAsync(request, cancellationToken);

        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.AsNoTracking().Where(u => u.Email == email)
            .Select(u => new { u.Id, u.Email, u.DisplayName })
            .FirstOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            logger.LogDebug("Password reset requested for an unknown address");
            return;
        }

        var now = UtcNow;
        var cooldownStart = now - _options.PasswordResetCooldown;
        if (await db.PasswordResetTokens.AnyAsync(t => t.UserId == user.Id && t.CreatedAtUtc > cooldownStart, cancellationToken))
        {
            logger.LogInformation("Password reset for user {UserId} skipped: a link was sent recently", user.Id);
            return;
        }

        // Only the newest link works.
        var open = await db.PasswordResetTokens.Where(t => t.UserId == user.Id && t.UsedAtUtc == null).ToListAsync(cancellationToken);
        foreach (var older in open) older.MarkUsed(now);
        db.PasswordResetTokens.RemoveRange(await db.PasswordResetTokens
            .Where(t => t.UserId == user.Id && t.ExpiresAtUtc < now.AddDays(-1)).ToListAsync(cancellationToken)); // housekeeping

        var value = tokenService.CreateRefreshToken(); // random opaque value; only its hash is stored
        db.PasswordResetTokens.Add(PasswordResetToken.Issue(user.Id, tokenService.HashRefreshToken(value), now, _options.PasswordResetLifetime));
        await db.SaveChangesAsync(cancellationToken);

        // The token travels in the URL fragment: it is never sent to a server, a proxy log or a Referer header.
        var link = $"{_options.PublicWebUrl.TrimEnd('/')}/reset-password#token={value}";
        outbox.Enqueue(AccountEmails.PasswordReset(user.Email, user.DisplayName, link, _options.PasswordResetLifetime));
        logger.LogInformation("Password reset link issued for user {UserId}", user.Id);
    }

    public async Task ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await resetValidator.ValidateAndThrowAsync(request, cancellationToken);

        var now = UtcNow;
        var hash = tokenService.HashRefreshToken(request.Token);
        var token = await db.PasswordResetTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null || !token.IsUsable(now)) throw InvalidLink();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == token.UserId, cancellationToken) ?? throw InvalidLink();

        // One unit of work: the link is spent, the password changes and every session ends, or nothing happens at all.
        token.MarkUsed(now);
        user.ChangePasswordHash(passwordHasher.Hash(request.NewPassword));
        await AccountSessions.EndAsync(db, user.Id, exceptTokenId: null, cancellationToken);
        var others = await db.PasswordResetTokens.Where(t => t.UserId == user.Id && t.UsedAtUtc == null && t.Id != token.Id).ToListAsync(cancellationToken);
        foreach (var other in others) other.MarkUsed(now);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw InvalidLink(); // a concurrent request spent the same link first
        }

        // The recovered owner is not locked out by earlier failed sign-ins.
        await loginThrottles.ClearAsync(AuthService.ThrottleKey(user.Email), cancellationToken);
        outbox.Enqueue(AccountEmails.PasswordChanged(user.Email, user.DisplayName));
        logger.LogInformation("User {UserId} reset their password", user.Id);
    }

    private static ValidationException InvalidLink() =>
        new([new ValidationFailure("token", "This reset link is invalid or has expired.")]);
}
