using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class ThunkFollowTests {
    [Fact]
    public void A_sickle_copys_own_touch_is_left_out() {
        // its own touch rang the pin 0.5 to 2 s from the host's (2026-12-08_114122-sweep-pair3)
        Assert.True(ThunkFollow.SkipsTouch("Vampire Gnat Sickle(Clone)", "Control", released: false));
    }

    [Fact]
    public void A_copy_let_go_touches_on_its_own() {
        // past the prediction and MaxWait with no update (the host's game stopped, or gone) it flies by itself, and
        // only its own touch ends its flight and turns its hurt box off
        Assert.False(ThunkFollow.SkipsTouch("Vampire Gnat Sickle(Clone)", "Control", released: true));
    }

    [Fact]
    public void Other_copies_and_the_sickles_other_fsms_touch_as_before() {
        Assert.False(ThunkFollow.SkipsTouch("Vampire Gnat Sickle(Clone)", "Dust Effects", released: false));
        Assert.False(ThunkFollow.SkipsTouch("BoneBeast AtkBell(Clone)", "Control", released: false));
        Assert.False(ThunkFollow.SkipsTouch("Vampire Gnat", "Control", released: false));
    }
}
