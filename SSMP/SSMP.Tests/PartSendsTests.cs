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

    [Theory] // a Dock Coal Spear's blast never hurt in the friend's game (2026-12-29_010325, _010904)
    [InlineData(true, false, false, true)]
    [InlineData(false, true, true, true)]
    [InlineData(false, true, false, false)] // its sparks wait for the next regular update
    [InlineData(false, false, true, false)] // a slash, not by the rule: as before
    public void A_flung_things_hurt_box_goes_out_as_it_switches(bool listed, bool byRule, bool hurtBox, bool now) =>
        Assert.Equal(now, PartSends.GoesNow(listed, byRule, hurtBox));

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
