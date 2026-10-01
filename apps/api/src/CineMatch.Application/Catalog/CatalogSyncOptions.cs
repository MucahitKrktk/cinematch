namespace CineMatch.Application.Catalog;

public sealed class CatalogSyncOptions
{
    public const string SectionName = "Catalog:Sync";

    /// <summary>Runs the background catalog worker. Startup never waits for a sync.</summary>
    public bool Enabled { get; set; } = true;

    public TimeSpan InitialDelay { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>How often the worker wakes up to check for due work.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Full discovery refresh cadence (incremental upsert of all pools).</summary>
    public TimeSpan DiscoveryInterval { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Provider trending lists (day/week) refresh cadence.</summary>
    public TimeSpan TrendsInterval { get; set; } = TimeSpan.FromHours(6);

    /// <summary>Titles enriched with full details per worker cycle.</summary>
    public int EnrichmentBatchSize { get; set; } = 60;

    /// <summary>Details older than this are refreshed (lowest priority).</summary>
    public TimeSpan DetailsMaxAge { get; set; } = TimeSpan.FromDays(30);

    /// <summary>Upper bound for the on-demand enrichment a detail request may wait for.</summary>
    public TimeSpan ImmediateEnrichmentTimeout { get; set; } = TimeSpan.FromSeconds(2.5);

    /// <summary>
    /// After an on-demand enrichment fails (provider down or slow), detail requests stop waiting for the provider this
    /// long: they are served from stored data at once and background enrichment completes them when it recovers.
    /// </summary>
    public TimeSpan ImmediateEnrichmentCooldown { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Consecutive page/item failures after which a run stops (provider likely down).</summary>
    public int MaxConsecutiveFailures { get; set; } = 3;
}
