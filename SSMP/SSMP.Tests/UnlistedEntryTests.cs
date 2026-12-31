using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

// (0.7.4) which things with health become a shared enemy though no registry entry names them; the cases as in the room
// dumps (NOTES 4000)
public class UnlistedEntryTests {
    [Fact]
    public void Somebody_to_talk_to_stays_each_games_own() =>
        Assert.NotNull(RegistryPick.WhyNotUnlisted("Mapper Spar NPC", null, 600, true, false, false, talks: true));

    [Fact]
    public void An_enemy_no_entry_names_is_shared() {
        // Slab_14's alarm prisoner: 12 health, its own scripts, nothing above it
        Assert.Null(RegistryPick.WhyNotUnlisted("Slab Alarm Prisoner (1)", null, 12, true, false, false));
        Assert.Null(RegistryPick.WhyNotUnlisted("Slab Alarm Prisoner Fly (2)", "Slab Prisoner Set (1)", 9, true, false, false));
    }

    [Theory]
    [InlineData("Music Box Bell 1", "Bell Holder", 0, false)] // Library_16: rung by a hit, no health
    [InlineData("red_memory_silk_pod0007 (2)", "End Scenery", 0, false)]
    [InlineData("barnacle_hammocks__0000_1 pirate", "Wave 1", 0, true)] // Bay_Fort_04: a script, no health
    [InlineData("Song Pilgrim Target", "Garmond Scene", 5, false)] // Library_09: health, no script
    public void Scenery_with_no_health_or_no_script_stays_each_games_own(string name, string parent, int hp, bool script) =>
        Assert.NotNull(RegistryPick.WhyNotUnlisted(name, parent, hp, script, false, false));

    [Fact]
    public void A_part_of_an_enemy_goes_with_it() {
        // the Skull Tyrant's receiver has no script; one that had would still be his
        Assert.NotNull(RegistryPick.WhyNotUnlisted("Pierce Dmg Receiver", "Skull King", 9999999, true, true, false));
    }

    [Fact]
    public void A_kind_left_off_the_list_on_purpose_stays_off() {
        // a check's twin takes its kind off the list to bring the old fault back; so do scent piles, which are no enemy
        Assert.NotNull(RegistryPick.WhyNotUnlisted("Bay Pirate Hulk", "Wave 1", 90, true, false, false, offList: true));
    }

    [Fact]
    public void A_dead_bosss_talk_stays_each_games_own() =>
        // Clover_10: Corpse Green Prince(Clone)/NPC, 1000 health and a script
        Assert.NotNull(RegistryPick.WhyNotUnlisted("NPC", "Corpse Green Prince(Clone)", 1000, true, false, true));

    [Fact]
    public void A_lily_pads_biter_stays_each_games_own() {
        // the pad bites the player who stands on it, in that player's own game
        Assert.NotNull(RegistryPick.WhyNotUnlisted("Enemy", "Lilypad Plat (3)", 70, true, false, false));
        Assert.Null(RegistryPick.WhyNotUnlisted("Enemy", "Wave 1", 70, true, false, false));
    }
}
