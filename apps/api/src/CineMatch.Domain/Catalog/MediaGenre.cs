namespace CineMatch.Domain.Catalog;

public sealed class MediaGenre
{
    private MediaGenre() { }

    internal MediaGenre(Media media, Genre genre, int position)
    {
        MediaId = media.Id;
        GenreId = genre.Id;
        Genre = genre;
        Position = position;
    }

    public Guid MediaId { get; private set; }
    public Guid GenreId { get; private set; }
    public Genre Genre { get; private set; } = null!;

    /// <summary>Provider ordering; the first genres are the most representative.</summary>
    public int Position { get; private set; }

    internal void MoveTo(int position) => Position = position;
}
