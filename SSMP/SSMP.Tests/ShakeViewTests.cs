using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class ShakeViewTests {
    [Theory]
    [InlineData(false, false, true, true)] // the local player's own: as in the game alone, shown or not
    [InlineData(false, true, true, true)]
    [InlineData(true, true, true, true)] // a remote hit's shake whose source shows here
    [InlineData(true, false, true, false)] // ... out of view: left out
    [InlineData(true, false, false, true)] // the switch off: as before 0.3.21
    public void A_remote_hit_shakes_this_screen_only_while_its_source_shows(bool remote, bool shows, bool on, bool shakes) {
        Assert.Equal(shakes, ShakeView.Shakes(remote, shows, on));
    }

    [Theory]
    [InlineData(false, false, true, false)] // this game's hero's hit: not another player's
    [InlineData(true, true, true, true)] // another player's hit
    [InlineData(true, false, true, false)] // an enemy's or a boss's hit (Moorwing's sickle on Greymoor_05's sign)
    [InlineData(true, false, false, true)] // the switch off: every hit not of this game's hero, as before 0.7
    public void Only_another_players_own_hit_counts_for_the_rule(bool notOwnHero, bool otherPlayer, bool onlyPlayers,
        bool counts) {
        Assert.Equal(counts, ShakeView.Counts(notOwnHero, otherPlayer, onlyPlayers));
    }

    [Theory]
    [InlineData(true, true, false, true, true)] // the local player's tink
    [InlineData(false, true, true, true, true)] // a remote tink in view
    [InlineData(false, true, false, true, false)] // ... out of view
    [InlineData(false, true, true, false, false)] // the switch off: no remote tink shakes, as before
    [InlineData(false, false, false, false, true)] // remote attacks not kept off the local hero: as the game alone
    public void A_remote_tink_shakes_this_screen_only_while_it_shows(bool local, bool keepsOut, bool shows, bool on,
        bool shakes) {
        Assert.Equal(shakes, ShakeView.TinkShakes(local, keepsOut, shows, on));
    }

    // (0.7.1, NOTES 3044 and 3125) a fossil's arriving hits: the world's only with an enemy and no hero beside it
    [Theory]
    [InlineData(2f, null, true, true)] // a player's hit that beat the copy of the swing
    [InlineData(8f, 3f, true, true)] // ... with an enemy beside it too
    [InlineData(34f, 3f, true, false)] // the Driller's charge, no hero near: the world's, so it shakes as alone
    [InlineData(null, 8f, true, false)] // ... and no other hero in the room
    [InlineData(15f, null, true, true)] // a Straight Pin from 15 units, its copy a miss (NOTES 42774): the player's
    [InlineData(15f, 20f, true, true)] // ... an enemy in the room, not by the fossil
    [InlineData(34f, 3f, false, true)] // the switch off: every arrival counts, as before
    public void A_fossils_arriving_hits_are_the_worlds_only_with_an_enemy_and_no_hero_beside_it(float? hero, float? enemy,
        bool on, bool byPlayer) {
        Assert.Equal(byPlayer, ShakeView.ArrivalByPlayer(hero, enemy, on));
    }
}
