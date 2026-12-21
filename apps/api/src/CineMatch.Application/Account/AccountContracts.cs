namespace CineMatch.Application.Account;

public sealed record UpdateProfileRequest(string DisplayName);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record DeleteAccountRequest(string Password);

public sealed record ExportAccountDto(
    string Email, string DisplayName, DateTime CreatedAtUtc, DateTime? LastLoginAtUtc, DateTime? OnboardingCompletedAtUtc);

public sealed record ExportLibraryItemDto(
    Guid MediaId, string Title, string MediaType, bool Watched, DateTime? WatchedAtUtc, bool InWatchlist, DateTime? WatchlistedAtUtc,
    bool Favorite, DateTime? FavoritedAtUtc, string Reaction, DateTime? ReactedAtUtc, byte? Rating, DateTime? RatedAtUtc);

public sealed record ExportEventDto(Guid MediaId, string Title, string Type, string Source, byte? Rating, DateTime OccurredAtUtc);

public sealed record ExportListItemDto(Guid MediaId, string Title, DateTime AddedAtUtc);

public sealed record ExportListDto(string Name, string? Description, DateTime CreatedAtUtc, DateTime UpdatedAtUtc, IReadOnlyList<ExportListItemDto> Items);

public sealed record ExportReviewDto(Guid MediaId, string Title, string Body, bool ContainsSpoilers, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

public sealed record ExportReportDto(string MediaTitle, string Reason, string? Note, DateTime FiledAtUtc);

public sealed record ExportFollowingDto(Guid UserId, string DisplayName, DateTime FollowedAtUtc);

public sealed record ExportImpressionDto(Guid MediaId, string Title, string Surface, int Position, DateTime ShownAtUtc);

public sealed record ExportMemberReportDto(string Reason, string? Note, DateTime FiledAtUtc);

public sealed record ExportBlockDto(Guid UserId, string DisplayName, DateTime BlockedAtUtc);

/// <summary>Everything the service holds about one member, and nothing about anyone else except the display names of the people they follow or blocked.</summary>
public sealed record AccountExportDto(
    DateTime ExportedAtUtc,
    ExportAccountDto Account,
    IReadOnlyList<ExportLibraryItemDto> Library,
    IReadOnlyList<ExportEventDto> InteractionHistory,
    IReadOnlyList<ExportListDto> Lists,
    IReadOnlyList<ExportReviewDto> Reviews,
    IReadOnlyList<ExportReportDto> ReviewReportsFiled,
    IReadOnlyList<ExportMemberReportDto> MemberReportsFiled,
    IReadOnlyList<ExportBlockDto> Blocked,
    IReadOnlyList<ExportFollowingDto> Following,
    int FollowerCount,
    IReadOnlyList<ExportImpressionDto> RecommendationHistory,
    bool RecommendationHistoryTruncated);
