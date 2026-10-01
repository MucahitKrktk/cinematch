using CineMatch.Domain.Common;

namespace CineMatch.Domain.Catalog;

public enum TrendWindow
{
    Day = 1,
    Week = 2,
}

/// <summary>Which provider list a trend rank comes from: mixed, movies only or series only.</summary>
public enum TrendScope
{
    All = 1,
    Movie = 2,
    TvShow = 3,
}

/// <summary>
/// One position of a provider's trending list (e.g. TMDB trending/movie/day) as last imported. Provider data only:
/// CineMatch user behaviour never feeds it. A list is replaced as a whole, so its rows share one provider and capture time.
/// </summary>
public sealed class MediaTrend
{
    private MediaTrend() { }

    public MediaTrend(TrendWindow window, TrendScope scope, int rank)
    {
        if (rank < 1) throw new DomainException("Trend rank starts at 1.");
        Window = window;
        Scope = scope;
        Rank = rank;
    }

    public TrendWindow Window { get; private set; }
    public TrendScope Scope { get; private set; }
    public int Rank { get; private set; }
    public Guid MediaId { get; private set; }
    public Media Media { get; private set; } = null!;

    /// <summary>Source of the list, e.g. "tmdb".</summary>
    public string Provider { get; private set; } = null!;

    /// <summary>The provider's own trend/popularity score at capture time (TMDB popularity), if it sent one.</summary>
    public double? ProviderScore { get; private set; }

    public DateTime CapturedAtUtc { get; private set; }

    public void Assign(Guid mediaId, string provider, double? providerScore, DateTime capturedAtUtc)
    {
        MediaId = mediaId;
        Provider = provider;
        ProviderScore = providerScore;
        CapturedAtUtc = capturedAtUtc;
    }
}
