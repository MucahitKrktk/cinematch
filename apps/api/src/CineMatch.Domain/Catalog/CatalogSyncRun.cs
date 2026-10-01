using CineMatch.Domain.Common;

namespace CineMatch.Domain.Catalog;

public enum CatalogSyncKind
{
    Discovery = 1,
    Enrichment = 2,
    Trends = 3,
}

public enum CatalogSyncStatus
{
    Running = 1,
    Succeeded = 2,
    /// <summary>Finished, but some pages/items failed; everything else was saved.</summary>
    PartiallyFailed = 3,
    Failed = 4,
    Cancelled = 5,
}

/// <summary>Audit/diagnostic record of one sync run (surfaced by the catalog health check).</summary>
public sealed class CatalogSyncRun : Entity
{
    public const int MaxErrorLength = 1000;

    private CatalogSyncRun() { }

    public CatalogSyncKind Kind { get; private set; }
    public string Provider { get; private set; } = null!;
    public CatalogSyncStatus Status { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public int PagesProcessed { get; private set; }
    public int Inserted { get; private set; }
    public int Updated { get; private set; }
    public int Skipped { get; private set; }
    public int Failures { get; private set; }
    public string? LastError { get; private set; }

    public static CatalogSyncRun Start(CatalogSyncKind kind, string provider, DateTime nowUtc) =>
        new() { Kind = kind, Provider = provider, Status = CatalogSyncStatus.Running, StartedAtUtc = nowUtc };

    public void RecordBatch(int inserted, int updated, int skipped)
    {
        PagesProcessed++;
        Inserted += inserted;
        Updated += updated;
        Skipped += skipped;
    }

    public void RecordFailure(string error)
    {
        Failures++;
        LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
    }

    public void Complete(DateTime nowUtc, bool cancelled = false)
    {
        CompletedAtUtc = nowUtc;
        Status = cancelled ? CatalogSyncStatus.Cancelled
            : Failures == 0 ? CatalogSyncStatus.Succeeded
            : PagesProcessed == 0 && Inserted + Updated == 0 ? CatalogSyncStatus.Failed
            : CatalogSyncStatus.PartiallyFailed;
    }
}
