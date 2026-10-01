namespace CineMatch.Domain.Common;

/// <summary>Timestamps are stamped in UTC by the persistence layer.</summary>
public interface IAuditable
{
    DateTime CreatedAtUtc { get; set; }
    DateTime UpdatedAtUtc { get; set; }
}
