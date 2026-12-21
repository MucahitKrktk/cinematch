using CineMatch.Application.Abstractions.Email;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Account;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CineMatch.Application.Moderation;

/// <summary>Tells moderators by e-mail that a report is waiting, so reports are answered without someone watching the queue.</summary>
public interface IModeratorAlerts
{
    /// <summary>Call after a report is saved. A burst of reports sends one mail per <see cref="ModeratorAlerts.Quiet"/>, not one each.</summary>
    Task ReportFiledAsync(CancellationToken cancellationToken);
}

public sealed class ModeratorAlerts(IAppDbContext db, IEmailOutbox outbox, IOptions<AccountOptions> options, TimeProvider timeProvider) : IModeratorAlerts
{
    public static readonly TimeSpan Quiet = TimeSpan.FromHours(1);

    public async Task ReportFiledAsync(CancellationToken cancellationToken)
    {
        var since = timeProvider.GetUtcNow().UtcDateTime - Quiet;
        var recent = await db.ReviewReports.CountAsync(r => r.CreatedAtUtc > since, cancellationToken)
            + await db.MemberReports.CountAsync(r => r.CreatedAtUtc > since, cancellationToken);
        if (recent > 1) return;

        var moderators = await db.Users.AsNoTracking().Where(u => u.IsModerator).Select(u => new { u.Email, u.DisplayName }).ToListAsync(cancellationToken);
        foreach (var moderator in moderators)
        {
            outbox.Enqueue(new EmailMessage(
                moderator.Email,
                "CineMatch — Yeni şikâyet",
                $"""
                Merhaba {moderator.DisplayName},

                İncelenmeyi bekleyen yeni bir şikâyet var. Şikâyetleri buradan inceleyebilirsin:

                {options.Value.PublicWebUrl.TrimEnd('/')}/moderation

                Şikâyetler en geç 24 saat içinde sonuçlandırılmalıdır.
                """));
        }
    }
}
