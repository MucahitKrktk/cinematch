using CineMatch.Domain.Common;

namespace CineMatch.Domain.Catalog;

/// <summary>
/// "People who liked this also liked…": one entry of the provider's own list for a title (rank 1 = closest).
/// Only titles the catalog holds are kept. Directed: the other title has its own list.
/// </summary>
public sealed class MediaSimilar
{
    private MediaSimilar() { }

    public MediaSimilar(Guid mediaId, Guid similarId, int rank)
    {
        if (mediaId == similarId) throw new DomainException("A title is not similar to itself.");
        MediaId = mediaId;
        SimilarId = similarId;
        MoveTo(rank);
    }

    public Guid MediaId { get; private set; }
    public Guid SimilarId { get; private set; }
    public int Rank { get; private set; }

    public void MoveTo(int rank)
    {
        if (rank < 1) throw new DomainException("Similarity rank starts at 1.");
        Rank = rank;
    }
}
