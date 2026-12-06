using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class FlipFollowTests {
    // NOTES 1243: the Clover Dancers' Tornado_Spin flipped in the host's game alone; the copy takes the host's sign
    [Fact]
    public void A_copy_takes_the_hosts_flip() => Assert.Equal(-1.2f, FlipFollow.Took(1.2f, -1.2f));

    [Fact]
    public void A_copy_flipped_back_takes_the_hosts_unflipped_sign() => Assert.Equal(1.2f, FlipFollow.Took(-1.2f, 1.2f));

    // only the sign is taken: the copy's own size stays
    [Fact]
    public void A_copy_keeps_its_own_size() => Assert.Equal(-0.8f, FlipFollow.Took(0.8f, -1.2f));
}
