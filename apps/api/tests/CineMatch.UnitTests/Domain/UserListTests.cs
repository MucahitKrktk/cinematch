using CineMatch.Domain.Common;
using CineMatch.Domain.Lists;

namespace CineMatch.UnitTests.Domain;

public sealed class UserListTests
{
    private static readonly DateTime Now = new(2026, 9, 24, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Name_and_description_are_trimmed_and_a_blank_description_is_none()
    {
        var list = UserList.Create(Guid.NewGuid(), "  Nolan  ", "   ");
        Assert.Equal(("Nolan", (string?)null), (list.Name, list.Description));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_list_needs_a_name(string name) =>
        Assert.Throws<DomainException>(() => UserList.Create(Guid.NewGuid(), name, null));

    [Fact]
    public void Lengths_are_bounded()
    {
        Assert.Throws<DomainException>(() => UserList.Create(Guid.NewGuid(), new string('a', UserList.MaxNameLength + 1), null));
        Assert.Throws<DomainException>(() => UserList.Create(Guid.NewGuid(), "Ok", new string('a', UserList.MaxDescriptionLength + 1)));
        var list = UserList.Create(Guid.NewGuid(), new string('a', UserList.MaxNameLength), new string('b', UserList.MaxDescriptionLength));
        Assert.Equal(UserList.MaxNameLength, list.Name.Length);
    }

    [Fact]
    public void A_new_entry_touches_the_list_and_a_full_list_takes_no_more()
    {
        var list = UserList.Create(Guid.NewGuid(), "Dolu", null);
        var mediaId = Guid.NewGuid();

        var item = list.NewItem(mediaId, UserList.MaxItems - 1, Now);
        Assert.Equal((list.Id, mediaId, Now), (item.ListId, item.MediaId, item.AddedAtUtc));
        Assert.Equal(Now, list.UpdatedAtUtc);

        Assert.Throws<DomainException>(() => list.NewItem(Guid.NewGuid(), UserList.MaxItems, Now));
    }
}
