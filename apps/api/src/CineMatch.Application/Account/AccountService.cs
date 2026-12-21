using CineMatch.Application.Abstractions.Auth;
using CineMatch.Application.Abstractions.Email;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Auth;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Domain.Users;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Application.Account;

public interface IAccountService
{
    Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the password and ends every other session. <paramref name="currentRefreshToken"/> identifies the caller's own
    /// session, which stays signed in; without it every session ends.
    /// </summary>
    Task ChangePasswordAsync(Guid userId, string? currentRefreshToken, ChangePasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Permanently deletes the account and everything bound to it. Requires the password.</summary>
    Task DeleteAsync(Guid userId, DeleteAccountRequest request, CancellationToken cancellationToken);

    Task<AccountExportDto> ExportAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class AccountService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ILoginThrottleStore loginThrottles,
    IEmailOutbox outbox,
    TimeProvider timeProvider,
    IOptions<AccountOptions> options,
    IValidator<UpdateProfileRequest> profileValidator,
    IValidator<ChangePasswordRequest> changePasswordValidator,
    IValidator<DeleteAccountRequest> deleteValidator,
    ILogger<AccountService> logger) : IAccountService
{
    private readonly AccountOptions _options = options.Value;

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        await profileValidator.ValidateAndThrowAsync(request, cancellationToken);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User", userId);
        user.ChangeDisplayName(request.DisplayName);
        await db.SaveChangesAsync(cancellationToken);
        return UserDto.From(user);
    }

    public async Task ChangePasswordAsync(Guid userId, string? currentRefreshToken, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await changePasswordValidator.ValidateAndThrowAsync(request, cancellationToken);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User", userId);
        await VerifyPasswordAsync(user, request.CurrentPassword, "currentPassword", cancellationToken);

        var now = UtcNow;
        user.ChangePasswordHash(passwordHasher.Hash(request.NewPassword));

        Guid? keep = null;
        if (!string.IsNullOrWhiteSpace(currentRefreshToken) && currentRefreshToken.Length <= 512)
        {
            var hash = tokenService.HashRefreshToken(currentRefreshToken);
            keep = await db.RefreshTokens
                .Where(t => t.UserId == userId && t.TokenHash == hash && t.RevokedAtUtc == null && t.ExpiresAtUtc > now)
                .Select(t => (Guid?)t.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }
        await AccountSessions.EndAsync(db, userId, keep, cancellationToken);

        // A reset link requested before the change must not outlive it.
        var open = await db.PasswordResetTokens.Where(t => t.UserId == userId && t.UsedAtUtc == null).ToListAsync(cancellationToken);
        foreach (var token in open) token.MarkUsed(now);

        await db.SaveChangesAsync(cancellationToken);
        outbox.Enqueue(AccountEmails.PasswordChanged(user.Email, user.DisplayName));
        logger.LogInformation("User {UserId} changed their password", userId);
    }

    public async Task DeleteAsync(Guid userId, DeleteAccountRequest request, CancellationToken cancellationToken)
    {
        await deleteValidator.ValidateAndThrowAsync(request, cancellationToken);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User", userId);
        await VerifyPasswordAsync(user, request.Password, "password", cancellationToken);

        // One statement: every table that references the user (sessions, reset links, library, history, lists, reviews, follows in
        // both directions, recommendation impressions and shadow rows) is declared ON DELETE CASCADE, so none of it can be left behind.
        // Anonymous aggregates (shadow comparisons, health samples) never carried a user id.
        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken);
        await loginThrottles.ClearAsync(AuthService.ThrottleKey(user.Email), cancellationToken);
        logger.LogInformation("User {UserId} deleted their account", userId);
    }

    public async Task<AccountExportDto> ExportAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new ExportAccountDto(u.Email, u.DisplayName, u.CreatedAtUtc, u.LastLoginAtUtc, u.OnboardingCompletedAtUtc))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("User", userId);

        var library = (await (
            from i in db.UserMediaInteractions.AsNoTracking()
            join m in db.Media on i.MediaId equals m.Id
            where i.UserId == userId && (i.IsWatched || i.InWatchlist || i.IsFavorite || i.Reaction != Domain.Interactions.Reaction.None || i.Rating != null)
            orderby i.UpdatedAtUtc descending
            select new { i, Title = m.LocalizedTitle ?? m.Title, m.Type }).ToListAsync(cancellationToken))
            .Select(x => new ExportLibraryItemDto(
                x.i.MediaId, x.Title, x.Type.ToString(), x.i.IsWatched, x.i.WatchedAtUtc, x.i.InWatchlist, x.i.WatchlistedAtUtc,
                x.i.IsFavorite, x.i.FavoritedAtUtc, x.i.Reaction.ToString(), x.i.ReactedAtUtc, x.i.Rating, x.i.RatedAtUtc))
            .ToList();

        var history = (await (
            from e in db.InteractionEvents.AsNoTracking()
            join m in db.Media on e.MediaId equals m.Id
            where e.UserId == userId
            orderby e.OccurredAtUtc descending
            select new { e.MediaId, Title = m.LocalizedTitle ?? m.Title, e.Type, e.Source, e.Rating, e.OccurredAtUtc }).ToListAsync(cancellationToken))
            .Select(x => new ExportEventDto(x.MediaId, x.Title, x.Type.ToString(), x.Source.ToString(), x.Rating, x.OccurredAtUtc))
            .ToList();

        var lists = (await db.UserLists.AsNoTracking().Where(l => l.UserId == userId).OrderBy(l => l.CreatedAtUtc)
            .Select(l => new
            {
                l.Name, l.Description, l.CreatedAtUtc, l.UpdatedAtUtc,
                Items = l.Items.OrderBy(i => i.Position).Select(i => new { i.MediaId, Title = i.Media.LocalizedTitle ?? i.Media.Title, i.AddedAtUtc }).ToList(),
            })
            .ToListAsync(cancellationToken))
            .Select(l => new ExportListDto(l.Name, l.Description, l.CreatedAtUtc, l.UpdatedAtUtc,
                l.Items.Select(i => new ExportListItemDto(i.MediaId, i.Title, i.AddedAtUtc)).ToList()))
            .ToList();

        var reviews = await (
            from r in db.Reviews.AsNoTracking()
            join m in db.Media on r.MediaId equals m.Id
            where r.UserId == userId
            orderby r.CreatedAtUtc
            select new ExportReviewDto(r.MediaId, m.LocalizedTitle ?? m.Title, r.Body, r.ContainsSpoilers, r.CreatedAtUtc, r.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        var reports = (await (
            from rp in db.ReviewReports.AsNoTracking()
            where rp.ReporterId == userId
            join r in db.Reviews on rp.ReviewId equals r.Id
            join m in db.Media on r.MediaId equals m.Id
            orderby rp.CreatedAtUtc
            select new { Title = m.LocalizedTitle ?? m.Title, rp.Reason, rp.Note, rp.CreatedAtUtc }).ToListAsync(cancellationToken))
            .Select(x => new ExportReportDto(x.Title, x.Reason.ToString(), x.Note, x.CreatedAtUtc))
            .ToList();

        // The reported member is left out: naming them is not the caller's data.
        var memberReports = (await db.MemberReports.AsNoTracking().Where(r => r.ReporterId == userId).OrderBy(r => r.CreatedAtUtc)
                .Select(r => new { r.Reason, r.Note, r.CreatedAtUtc }).ToListAsync(cancellationToken))
            .Select(r => new ExportMemberReportDto(r.Reason.ToString(), r.Note, r.CreatedAtUtc))
            .ToList();
        var blocked = await (
            from b in db.UserBlocks.AsNoTracking()
            join u in db.Users on b.BlockedId equals u.Id
            where b.BlockerId == userId
            orderby b.CreatedAtUtc descending
            select new ExportBlockDto(u.Id, u.DisplayName, b.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        // Other members appear only as the public name of someone the caller chose to follow; followers are a count.
        var following = await (
            from f in db.UserFollows.AsNoTracking()
            join u in db.Users on f.FolloweeId equals u.Id
            where f.FollowerId == userId
            orderby f.CreatedAtUtc descending
            select new ExportFollowingDto(u.Id, u.DisplayName, f.CreatedAtUtc))
            .ToListAsync(cancellationToken);
        var followers = await db.UserFollows.AsNoTracking().CountAsync(f => f.FolloweeId == userId, cancellationToken);

        var impressionRows = await (
            from i in db.RecommendationImpressions.AsNoTracking()
            join m in db.Media on i.MediaId equals m.Id
            where i.UserId == userId
            orderby i.ShownAtUtc descending
            select new { i.MediaId, Title = m.LocalizedTitle ?? m.Title, i.Surface, i.Position, i.ShownAtUtc })
            .Take(_options.ExportMaxImpressions + 1)
            .ToListAsync(cancellationToken);
        var truncated = impressionRows.Count > _options.ExportMaxImpressions;
        var impressions = impressionRows.Take(_options.ExportMaxImpressions)
            .Select(x => new ExportImpressionDto(x.MediaId, x.Title, x.Surface.ToString(), x.Position, x.ShownAtUtc))
            .ToList();

        return new AccountExportDto(UtcNow, account, library, history, lists, reviews, reports, memberReports, blocked, following, followers, impressions, truncated);
    }

    /// <summary>
    /// Re-authentication for sensitive actions. Failures count against the same per-account throttle as sign-in, so a stolen
    /// access token cannot be used to guess the password.
    /// </summary>
    private async Task VerifyPasswordAsync(User user, string password, string field, CancellationToken cancellationToken)
    {
        var key = AuthService.ThrottleKey(user.Email);
        var now = UtcNow;
        var throttle = await db.LoginThrottles.AsNoTracking().FirstOrDefaultAsync(t => t.KeyHash == key, cancellationToken);
        if (throttle is not null && throttle.IsLocked(now, AuthService.MaxFailedLogins, AuthService.FailedLoginWindow))
            throw new TooManyAttemptsException(throttle.WindowStartedAtUtc + AuthService.FailedLoginWindow - now);

        if (passwordHasher.Verify(user.PasswordHash, password)) return;

        await loginThrottles.RecordFailureAsync(key, now, AuthService.FailedLoginWindow, cancellationToken);
        // A validation error, not a 401: the client must not mistake a wrong password for an expired session.
        throw new ValidationException([new ValidationFailure(field, "The password is incorrect.")]);
    }
}
