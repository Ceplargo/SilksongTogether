using Xunit;

namespace BossRule.Tests;

public class SlabCrestTests {
    // the non-presser at the host's win (slab_crest's red, local/t5_slab_crest_red_p3_01.log)
    [Fact]
    public void A_cloakless_hero_after_the_win_is_repaired() => Assert.True(SlabCrest.Repairs(true, "Cloakless"));

    // the fight still on: the intro gives the crest back, not this
    [Fact]
    public void A_cloakless_hero_before_the_win_is_left_alone() => Assert.False(SlabCrest.Repairs(false, "Cloakless"));

    // the presser back from a quit mid-fight (the world sweep's "lead rejoins")
    [Fact]
    public void A_presser_back_mid_fight_puts_the_cloakless_crest_back() =>
        Assert.True(SlabCrest.SwapsAtEntry(false, "Hunter", "Cloakless"));

    // after the win (the presser's own state then), still captured, or never captured
    [Fact]
    public void Other_entries_keep_their_crest() {
        Assert.False(SlabCrest.SwapsAtEntry(true, "Hunter", "Cloakless"));
        Assert.False(SlabCrest.SwapsAtEntry(false, "Cloakless", "Hunter"));
        Assert.False(SlabCrest.SwapsAtEntry(false, "Hunter", ""));
        Assert.False(SlabCrest.SwapsAtEntry(false, "Hunter", null));
    }

    // ruling 2: the friend not captured (cloaked) in the captured host's room (cloakless), and the other way round
    [Fact]
    public void A_game_in_the_other_fight_takes_the_scene_hosts() {
        Assert.Equal("Battle Cloakless", SlabCrest.FightToTake("Battle Cloaked", "Battle Cloakless"));
        Assert.Equal("Battle Cloaked", SlabCrest.FightToTake("Battle Cloakless", "Battle Cloaked"));
    }

    // the same fight, or a state that is no fight (won, visiting, not yet picked)
    [Fact]
    public void Otherwise_a_game_keeps_its_own() {
        Assert.Null(SlabCrest.FightToTake("Battle Cloakless", "Battle Cloakless"));
        Assert.Null(SlabCrest.FightToTake("Battle Completed", "Battle Cloakless"));
        Assert.Null(SlabCrest.FightToTake("Idle", "Battle Cloaked"));
        Assert.Null(SlabCrest.FightToTake("Battle Cloaked", "Battle Completed"));
        Assert.Null(SlabCrest.FightToTake("Battle Cloaked", null));
    }

    // the presser after the win, and anyone never captured
    [Fact]
    public void Another_crest_is_left_alone() {
        Assert.False(SlabCrest.Repairs(true, "Hunter"));
        Assert.False(SlabCrest.Repairs(true, null));
    }
}
