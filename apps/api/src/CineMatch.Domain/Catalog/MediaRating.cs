namespace CineMatch.Domain.Catalog;

/// <summary>An aggregate rating from an external source, normalized to 0-10.</summary>
public sealed class MediaRating
{
    private MediaRating() { }

    internal MediaRating(Guid mediaId, string source, decimal value, int? voteCount, DateTime updatedAtUtc)
    {
        MediaId = mediaId;
        Source = source;
        Update(value, voteCount, updatedAtUtc);
    }

    public Guid MediaId { get; private set; }
    public string Source { get; private set; } = null!;
    public decimal Value { get; private set; }
    public int? VoteCount { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    internal void Update(decimal value, int? voteCount, DateTime updatedAtUtc)
    {
        Value = value;
        VoteCount = voteCount;
        UpdatedAtUtc = updatedAtUtc;
    }
}
