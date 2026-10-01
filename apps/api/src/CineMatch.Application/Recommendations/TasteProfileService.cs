using CineMatch.Application.Taste;

namespace CineMatch.Application.Recommendations;

public interface ITasteProfileService
{
    Task<TasteProfile> BuildAsync(Guid? userId, CancellationToken cancellationToken);
}

/// <summary>Engine view of the shared taste read model (<see cref="ITasteSignalReader"/>): genre names as keys.</summary>
public sealed class TasteProfileService(ITasteSignalReader reader) : ITasteProfileService
{
    public async Task<TasteProfile> BuildAsync(Guid? userId, CancellationToken cancellationToken) =>
        userId is { } id ? ToProfile(await reader.ReadAsync(id, cancellationToken)) : TasteProfile.Empty;

    public static TasteProfile ToProfile(IEnumerable<TasteInput> inputs) =>
        TasteProfile.From(inputs.Select(i => new TasteSignal(i.MediaId, i.Title, i.Genres.Select(g => g.Name).ToList(), i.Weight)));
}
