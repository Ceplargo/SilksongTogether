using BossRule;
using Xunit;

namespace BossRule.Tests;

public class HeroHideTests {
    // the Widow's bind: the binder's hero hidden in its own game
    [Fact]
    public void A_hidden_hero_reads_back_hidden() =>
        Assert.Equal(("Hornet", false, 7), HeroHide.Parse(HeroHide.Message("Hornet", false, 7)));

    [Fact]
    public void A_shown_hero_reads_back_shown() => Assert.Equal(("a|b", true, 8), HeroHide.Parse(HeroHide.Message("a|b", true, 8)));

    [Theory]
    [InlineData("Hornet")]
    [InlineData("Hornet|1")]
    [InlineData("Hornet|2|3")]
    [InlineData("|1|3")]
    [InlineData("Hornet|1|x")]
    public void Anything_else_is_not_one(string text) => Assert.Null(HeroHide.Parse(text));

    [Fact]
    public void A_change_goes() => Assert.True(HeroHide.Sends(false, true, false));

    [Fact]
    public void Still_hidden_does_not_go_again() => Assert.False(HeroHide.Sends(false, false, false));

    [Fact]
    public void Nothing_goes_in_a_scene_change() => Assert.False(HeroHide.Sends(false, true, true));

    [Fact]
    public void A_rooms_first_look_goes_only_hidden() {
        Assert.True(HeroHide.Sends(false, null, false));
        Assert.False(HeroHide.Sends(true, null, false));
    }

    // (0.7.2) the Slab Jailer's spit, NOTES 3366: from the glob's hit to the last button press
    [Theory]
    [InlineData("Gooped Start", true)]
    [InlineData("Struggle Ready", true)]
    [InlineData("Struggle", true)]
    [InlineData("Burst Out", false)]
    [InlineData("Land", false)]
    [InlineData(null, false)]
    public void The_spit_holds_from_its_hit_to_the_last_press(string? state, bool holds) =>
        Assert.Equal(holds, HeroHide.SpitHolds(state));

    // under lag a hide then a show 0.1 s apart can come the other way round: the hide, older, is dropped
    [Fact]
    public void An_older_count_is_dropped() => Assert.False(HeroHide.Newer(4, 5));

    [Fact]
    public void A_newer_count_is_kept() {
        Assert.True(HeroHide.Newer(6, 5));
        Assert.True(HeroHide.Newer(0, null));
    }

    // (0.5.1) gate 2026-12-02_122123's widow_bind: the friend left her room first while the host's hero hid, so SSMP
    // dropped the host's leave and recycled its hidden copy; the pool handed it out again 64 returns later (probe_copy_pool)
    [Fact]
    public void A_copy_recycled_hidden_comes_in_drawn() {
        var copies = new HiddenCopies();
        Assert.Equal(("Hornet", false), copies.Heard(HeroHide.Message("Hornet", false, 3)));
        copies.Set("Hornet", false);
        Assert.True(copies.Entered("Hornet"));
        Assert.Equal(0, copies.Count);
    }

    // a hero still hidden tells the room again: its word hides the new copy, and an older word is still dropped
    [Fact]
    public void After_coming_in_a_newer_hide_hides_and_an_older_show_is_dropped() {
        var copies = new HiddenCopies();
        copies.Heard(HeroHide.Message("Hornet", false, 3));
        copies.Set("Hornet", false);
        copies.Entered("Hornet");
        Assert.Null(copies.Heard(HeroHide.Message("Hornet", true, 2)));
        Assert.Equal(("Hornet", false), copies.Heard(HeroHide.Message("Hornet", false, 4)));
    }

    [Fact]
    public void A_player_who_left_counts_from_one_again() {
        var copies = new HiddenCopies();
        copies.Heard(HeroHide.Message("Hornet", false, 9));
        copies.Set("Hornet", false);
        Assert.True(copies.Left("Hornet"));
        Assert.Equal(("Hornet", true), copies.Heard(HeroHide.Message("Hornet", true, 1)));
    }
}
