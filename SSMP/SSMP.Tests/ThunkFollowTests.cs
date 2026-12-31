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
    public void The_Ant_Queens_sickle_copys_own_touch_is_left_out() {
        // the copy touched the wall, was placed on the host's path again and touched it once more: two clinks for the
        // host's one (2026-12-21_152011-sweep-pair4)
        Assert.True(ThunkFollow.SkipsTouch("Carmelita Sickle(Clone)", "Control", released: false));
        Assert.False(ThunkFollow.SkipsTouch("Carmelita Sickle(Clone)", "Control", released: true));
        // the ordinary Bone Hunter Child's is another object, played as before
        Assert.False(ThunkFollow.SkipsTouch("Hunter Child Sickle(Clone)", "Control", released: false));
    }

    [Fact]
    public void Her_sickle_given_Thunk_sticks_at_the_terrain_by_the_hosts_place() {
        // Thunk puts its picture at the touch's contact point, which a copy whose own touch is left out never stored
        Assert.True(ThunkFollow.Sticks("Carmelita Sickle(Clone)", "Control", "Thunk"));
        Assert.False(ThunkFollow.Sticks("Carmelita Sickle(Clone)", "Control", "Break"));
        Assert.False(ThunkFollow.Sticks("Vampire Gnat Sickle(Clone)", "Control", "Thunk"));
    }

    [Fact]
    public void A_pin_given_the_state_that_looks_for_its_wall_is_put_where_the_hosts_stuck() {
        // Song Reed's: given Stick 0.05 s after the host's hit, short of the wall, its ray found none and it broke at
        // once, 13 of 50, the host's standing in the wall for 4 s (2026-12-29_055217)
        Assert.True(ThunkFollow.LooksForWall(rayBreaksIt: true, stands: true));
        Assert.False(ThunkFollow.LooksForWall(rayBreaksIt: true, stands: false)); // one that flies on keeps its place
        Assert.False(ThunkFollow.LooksForWall(rayBreaksIt: false, stands: true));
    }

    [Theory]
    [InlineData("Chef Maggot Blob(Clone)")]
    [InlineData("Chef Maggot Blob High(Clone)")]
    public void The_Roachkeeper_Chefs_blob_copy_lands_when_the_hosts_does(string blob) {
        // the copy burst on the floor's edge, the host's fell on past it: 0.3 s without its hurt box
        // (2026-12-24_050713-sweep-pair3)
        Assert.True(ThunkFollow.SkipsTouch(blob, "Control", released: false));
        Assert.False(ThunkFollow.SkipsTouch(blob, "Control", released: true));
        // the word it waits for is given to a copy in Fall (PassedStates keeps back Launch alone)
        Assert.False(PassedStates.Passed(blob, "Control", "Land", "Fall"));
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
