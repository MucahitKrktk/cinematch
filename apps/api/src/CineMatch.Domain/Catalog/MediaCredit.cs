using CineMatch.Domain.Common;

namespace CineMatch.Domain.Catalog;

public sealed class MediaCredit : Entity
{
    private MediaCredit() { }

    internal MediaCredit(Media media, Person person, CreditRole role, string? character, int order)
    {
        MediaId = media.Id;
        PersonId = person.Id;
        Person = person;
        Role = role;
        Character = character;
        Order = order;
    }

    public Guid MediaId { get; private set; }
    public Guid PersonId { get; private set; }
    public Person Person { get; private set; } = null!;
    public CreditRole Role { get; private set; }
    public string? Character { get; private set; }
    public int Order { get; private set; }
}
