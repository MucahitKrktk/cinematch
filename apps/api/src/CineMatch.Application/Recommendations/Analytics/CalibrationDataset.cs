using System.Security.Cryptography;
using System.Text;
using CineMatch.Application.Recommendations.V2;

namespace CineMatch.Application.Recommendations.Analytics;

/// <summary>
/// One real V1 impression with what the V2 engine would have known then and what happened afterwards. Contains no user id (only a
/// pseudonymous group key that changes with every export salt) and no title id: just features and outcomes.
/// </summary>
/// <param name="Affinity">Raw V2 personal affinity of the impressed title, from the user's state replayed to the moment (null when the title is not in the catalog snapshot).</param>
/// <param name="EvidenceState">0 = not enough evidence, 1 = low confidence, 2 = confident (V2's state at that moment).</param>
public sealed record CalibrationRow(
    string UserKey, string Surface, int Position, int? ShownMatch, int EvidenceBucket, double? Affinity, double? Confidence, int? EvidenceState,
    bool Mature, bool Eligible, bool Liked, bool Disliked, bool Watchlisted, double? HoursToOutcome);

public sealed record CalibrationSufficiency(
    int Rows, int Usable, int UsableConfident, int PositivesConfident, int Users, int RequiredConfident, int RequiredPositives, bool EnoughToConsiderFitting);

public sealed record CalibrationDataset(IReadOnlyList<CalibrationRow> Rows, CalibrationSufficiency Sufficiency);

/// <summary>
/// Builds the dataset a future V2 match calibration could be fitted on, from REAL V1 impressions and later interactions. This phase only
/// collects and counts: nothing is fitted and no percentage is produced. "Usable" rows are mature (their window is over) and eligible (no prior
/// state); "positive" = the user liked the title within the window. The fitting bar mirrors <see cref="MatchCalibrationTable.Assess"/>: five
/// display bands of at least 2,000 items and 50 positives each.
/// </summary>
public static class CalibrationDatasetBuilder
{
    public const int RequiredConfidentRows = 5 * 2_000;
    public const int RequiredPositives = 5 * 50;

    public static CalibrationDataset Build(
        IReadOnlyList<ListedItem> served, IReadOnlyList<InteractionRow> interactions, RecommenderV2 pipeline, TimeSpan window, DateTime asOfUtc, string exportSalt)
    {
        var eventsByUser = interactions.GroupBy(e => e.UserId).ToDictionary(g => g.Key, g => g.ToList());
        var eventsByPair = interactions.GroupBy(e => (e.UserId, e.MediaId)).ToDictionary(g => g.Key, g => g.OrderBy(e => e.AtUtc).ToArray());
        var rows = new List<CalibrationRow>(served.Count);

        foreach (var moment in served.GroupBy(i => (i.UserId, i.ShownAtUtc)))
        {
            var (userId, shownAt) = moment.Key;
            var userEvents = eventsByUser.GetValueOrDefault(userId) ?? [];
            var states = InteractionReplay.StatesBefore(userEvents, shownAt);
            var user = UserStateV2.From(states.Values, states.Values.SelectMany(s => s.PendingEvents), userId.ToString("N"));
            var profile = pipeline.Profile(user, shownAt);
            var evidence = ShadowMetrics.EvidenceBucket(states.Values.Count(s => s.HasState));
            var key = UserKey(userId, exportSalt);

            foreach (var item in moment)
            {
                double? affinity = pipeline.Index.Titles.TryGetValue(item.MediaId, out var title)
                    ? Math.Clamp(ContentEngineV2.Affinity(title, profile, pipeline.Index.Stats).Total, -1, 1)
                    : null;
                var outcome = OutcomeAttribution.Evaluate(item, eventsByPair, window, asOfUtc);
                rows.Add(new CalibrationRow(key, item.Surface.ToString(), item.Position, item.MatchPercent, evidence, affinity, affinity is null ? null : profile.Confidence,
                    affinity is null ? null : (int)profile.State, outcome.Mature, outcome.Mature && !outcome.PriorState, outcome.Liked, outcome.Disliked, outcome.Watchlisted, outcome.HoursToFirst));
            }
        }

        var usable = rows.Where(r => r.Eligible).ToList();
        var confident = usable.Where(r => r.EvidenceState == 2 && r.Affinity is not null).ToList();
        var sufficiency = new CalibrationSufficiency(rows.Count, usable.Count, confident.Count, confident.Count(r => r.Liked), rows.Select(r => r.UserKey).Distinct().Count(),
            RequiredConfidentRows, RequiredPositives, confident.Count >= RequiredConfidentRows && confident.Count(r => r.Liked) >= RequiredPositives);
        return new CalibrationDataset(rows, sufficiency);
    }

    /// <summary>Pseudonymous, salted and truncated: rows of one user stay groupable inside an export, and cannot be linked across exports or back to a user.</summary>
    public static string UserKey(Guid userId, string salt) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(salt), userId.ToByteArray()), 0, 6).ToLowerInvariant();
}
