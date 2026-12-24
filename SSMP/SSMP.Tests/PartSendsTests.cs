using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7.1 looks: Trobbio's blast box opened up to 118 ms after the host's, on a blast already risen (2026-12-20_020503-sweep-pair2)
public class PartSendsTests {
    [Theory]
    [InlineData("Burst C", true)]
    [InlineData("Flare Glitter 3", true)]
    [InlineData("Bone_Boulder SK", false)]
    [InlineData("Bursting Rock", false)]
    [InlineData("Burst Effects", false)] // another enemy's
    [InlineData("Burst Effect(Clone)", false)]
    public void Only_his_stages_objects_go_out_at_a_switch(string name, bool listed) =>
        Assert.Equal(listed, PartSends.Lists(name));

    [Fact]
    public void A_part_switched_since_the_last_update_is_seen() {
        var sent = PartBits.Pack(new[] { true, false, false });
        Assert.False(PartSends.Switched(sent, 0, true));
        Assert.True(PartSends.Switched(sent, 0, false));
        Assert.True(PartSends.Switched(sent, 2, true));
        Assert.False(PartSends.Switched(null, 2, true));
        Assert.False(PartSends.Switched(sent, PartBits.Max, true)); // no update carries it: it would go out every frame
    }
}
