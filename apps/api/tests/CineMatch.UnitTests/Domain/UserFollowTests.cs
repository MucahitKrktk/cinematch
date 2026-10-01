using CineMatch.Domain.Common;
using CineMatch.Domain.Social;
using CineMatch.Domain.Users;

namespace CineMatch.UnitTests.Domain;

public sealed class UserFollowTests
{
    [Fact]
    public void Nobody_follows_themselves()
    {
        var id = Guid.NewGuid();
        Assert.Throws<DomainException>(() => UserFollow.Create(id, id, DateTime.UtcNow));
        var follow = UserFollow.Create(id, Guid.NewGuid(), DateTime.UtcNow);
        Assert.Equal(id, follow.FollowerId);
    }

    [Fact]
    public void People_search_text_comes_from_the_display_name_only()
    {
        var user = User.Create("Gizli.Adres@Example.com", "  Işık Çınar ", "hash");
        Assert.Equal("isik cinar", user.SearchText);
        Assert.DoesNotContain("gizli", user.SearchText);
    }
}
