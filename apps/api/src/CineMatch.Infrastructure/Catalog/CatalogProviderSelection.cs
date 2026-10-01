namespace CineMatch.Infrastructure.Catalog;

public enum CatalogProviderKind
{
    /// <summary>No provider: sync is off, the existing catalog keeps being served.</summary>
    None = 0,
    Tmdb = 1,
    /// <summary>Embedded 30-title catalog; local development and tests only.</summary>
    Development = 2,
}

/// <summary>Decided once at startup from configuration.</summary>
public sealed record CatalogProviderSelection(CatalogProviderKind Kind)
{
    public static CatalogProviderSelection Select(bool tmdbConfigured, bool allowDevelopmentCatalog) =>
        new(tmdbConfigured ? CatalogProviderKind.Tmdb
            : allowDevelopmentCatalog ? CatalogProviderKind.Development
            : CatalogProviderKind.None);
}
