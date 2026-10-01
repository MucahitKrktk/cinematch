namespace CineMatch.Infrastructure.Recommendations;

/// <summary>Impressions: what recommendation surfaces served (measurement only). <c>Recommendations:Impressions</c>.</summary>
public sealed class ImpressionOptions
{
    public const string SectionName = "Recommendations:Impressions";

    /// <summary>Off = nothing is queued or written.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Served lists waiting to be written; when full new ones are dropped (never blocks a response).</summary>
    public int QueueCapacity { get; set; } = 2_048;

    /// <summary>Served lists written per transaction.</summary>
    public int BatchSize { get; set; } = 200;

    /// <summary>How long the writer lets a batch fill before writing it.</summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromSeconds(2);
}

/// <summary>
/// V2 shadow comparisons next to the served V1 list. <c>Recommendations:Shadow</c>. Off by default; also builds no catalog snapshot when off.
/// Read through <c>IOptionsMonitor</c>: changing <see cref="Enabled"/>, <see cref="SampleRate"/> or <see cref="MaxJobAge"/> in the configuration
/// source (appsettings reload, a mounted config file, a configuration provider) takes effect without a restart — that is the kill switch.
/// </summary>
public sealed class ShadowOptions
{
    public const string SectionName = "Recommendations:Shadow";

    public bool Enabled { get; set; }

    /// <summary>
    /// Share of USERS whose eligible requests are also computed by V2, 0–1 (deterministic per user, see <see cref="ShadowSampling"/>).
    /// The default is deliberately small: enabling shadow without choosing a rate never means 100 %.
    /// </summary>
    public double SampleRate { get; set; } = 0.05;

    /// <summary>Changing the salt draws a different cohort for the same rate (users are sampled by hash(salt, user)).</summary>
    public string SamplingSalt { get; set; } = "shadow-v1";

    /// <summary>
    /// Also store the titles the shadow engine would have suggested (<c>shadow_recommendations</c>: user-linked, short retention) so later
    /// interactions can be checked against them offline. Off = only the anonymous comparison rows; outcome attribution then has V1 only.
    /// </summary>
    public bool RecordLists { get; set; } = true;

    public int QueueCapacity { get; set; } = 256;

    /// <summary>A queued comparison older than this is dropped: the user's state has moved on and the numbers would mislead.</summary>
    public TimeSpan MaxJobAge { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>Catalog snapshot lifecycle for V2. <c>Recommendations:Snapshot</c>.</summary>
public sealed class SnapshotOptions
{
    public const string SectionName = "Recommendations:Snapshot";

    /// <summary>How often the catalog version is probed (a rebuild happens only when it changed).</summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>First retry delay after a failed build; doubles up to <see cref="MaxRetryDelay"/>.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(10);
}

/// <summary>Retention of the measurement tables. <c>Recommendations:Retention</c>.</summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Recommendations:Retention";

    public TimeSpan Impressions { get; set; } = TimeSpan.FromDays(30);
    public TimeSpan ShadowComparisons { get; set; } = TimeSpan.FromDays(30);
    public TimeSpan ShadowRecommendations { get; set; } = TimeSpan.FromDays(30);
    public TimeSpan HealthSamples { get; set; } = TimeSpan.FromDays(90);
    public TimeSpan SweepInterval { get; set; } = TimeSpan.FromHours(6);

    /// <summary>Rows deleted per statement (keeps locks short on a large table).</summary>
    public int BatchSize { get; set; } = 5_000;
}

/// <summary>Periodic operational samples of the measurement pipeline. <c>Recommendations:Health</c>.</summary>
public sealed class HealthOptions
{
    public const string SectionName = "Recommendations:Health";

    public bool Enabled { get; set; } = true;

    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(5);
}
