namespace CineMatch.Application.Abstractions.Providers;

/// <summary>Biography and facts of a person in the catalog (cast and crew).</summary>
public interface IPersonProvider
{
    /// <summary>The provider name stored on <c>people.external_provider</c> for the people this source knows.</summary>
    string ProviderName { get; }

    /// <summary>Null when the source does not know the person. A failure throws.</summary>
    Task<PersonProfile?> GetProfileAsync(string externalId, CancellationToken cancellationToken);
}
