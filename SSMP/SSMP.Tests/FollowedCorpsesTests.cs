using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.2) The corpses that fly and burst where the scene host's do.</summary>
public class FollowedCorpsesTests {
    [Theory]
    [InlineData("Corpse Dock Bomber(Clone)", true)]
    [InlineData("Corpse Slab Fly BabyExploder(Clone)", true)] // the Brood Mother's small flies: it bounces, then bursts
    [InlineData("Corpse Slab Fly Broodmaster(Clone)", false)]
    [InlineData("Corpse Coral Warrior Grey(Clone)", true)] // 0.7.4: thrown towards each game's own player, by a pit
    [InlineData("Corpse Tormented Trobbio(Clone)", true)]
    public void These_corpses_follow_the_hosts(string corpse, bool want) =>
        Assert.Equal(want, FollowedCorpses.Has(corpse));

    [Theory]
    [InlineData("Corpse Coral Warrior Grey", true)]
    [InlineData("Corpse Tormented Trobbio(Clone)", true)]
    [InlineData("Corpse Trobbio", false)]
    [InlineData("Corpse Dock Bomber", false)] // its name is no enemy's: a copy never dropped it
    public void These_corpses_end_their_enemys_story_in_every_game(string corpse, bool want) =>
        Assert.Equal(want, FollowedCorpses.Ends(corpse));

    [Theory]
    [InlineData("Slab Fly Small Fresh", true)]
    [InlineData("Slab Fly Small Fresh (3)", true)]
    [InlineData("Slab Fly Small Fresh (3)(Clone)", true)]
    [InlineData("Slab Fly Small", false)]
    [InlineData("Coral Warrior Grey", true)]
    [InlineData("Dock Bomber", false)] // it throws bombs, so it has the component already
    public void An_enemy_that_spawns_nothing_gets_the_component_for_its_corpse(string enemy, bool want) =>
        Assert.Equal(want, FollowedCorpses.NeedsThrown(enemy));

    // 0.7.3: each game threw them itself, and they blew up to 28.6 units apart (2026-12-25_202702-enemies-pair2)
    [Theory]
    [InlineData("Corpse Bay Pirate Cannon(Clone)", "Chunks/Cannon")]
    [InlineData("Corpse Bay Pirate Cannon Transient(Clone)", "Chunks/Cannon")]
    [InlineData("Corpse Bay Pirate Bomber(Clone)", "Chunks/Cannonball")]
    [InlineData("Corpse Bay Pirate Bomber Transient(Clone)", "Chunks/Cannonball")]
    [InlineData("Corpse Bay Pirate Hookshot(Clone)", null)]
    [InlineData("Corpse Dock Bomber(Clone)", null)]
    public void A_dead_pirates_loose_piece_follows_the_hosts(string corpse, string? want) =>
        Assert.Equal(want, FollowedCorpses.PieceOf(corpse));

    // 0.7.3: a corpse the pool gives again throws its parts as it is spawned, so they have left it before it is asked for its
    // piece: not followed, its blast lay 5.2 and 6.8 units from the host's (Bay_Treasure_Island; NOTES 3686)
    [Theory]
    [InlineData("Corpse Bay Pirate Cannon Transient(Clone)", "Cannon")]
    [InlineData("Corpse Bay Pirate Bomber(Clone)", "Cannonball")]
    public void A_piece_that_has_left_its_corpse_is_found_by_the_parts_it_left_with(string corpse, string want) =>
        Assert.Equal(want, FollowedCorpses.InParts(FollowedCorpses.PieceOf(corpse)!));

    [Theory]
    [InlineData("Cannon")]
    [InlineData("Cannonball")]
    public void A_loose_piece_blows_on_the_hosts_word(string piece) {
        Assert.Equal(0f, OwnPauses.Timer("Antic", piece, "Control", "Antic", 0.9f, 1f));
        Assert.Equal(0f, OwnPauses.Timer("Antic", piece, "Control", "Idle", 0.4f, 0.5f)); // struck here first
        Assert.Equal(0.9f, OwnPauses.Timer("Antic", piece, "Control", "Explode", 0.9f, 1f));
        Assert.True(ThrownCopies.OwnParts(piece)); // its blast comes on once, by its own script
    }

    [Theory]
    [InlineData("Bay Pirate Cannonball(Clone)")]
    [InlineData("Cannon Base")]
    public void Another_object_is_no_loose_piece(string name) => Assert.False(FollowedCorpses.IsPiece(name));

    // 0.7.4: predicted falling as it lay, it bobbed in the other games and pushed its memento through the floor
    [Theory]
    [InlineData("Corpse Coral Warrior Grey(Clone)", 0f, 0f, true)]
    [InlineData("Corpse Coral Warrior Grey(Clone)", 10f, 0f, false)]
    [InlineData("Corpse Coral Warrior Grey(Clone)", 0f, -5f, false)]
    [InlineData("Corpse Dock Bomber(Clone)", 0f, 0f, false)]
    public void An_ending_body_lies_still_with_the_hosts(string corpse, float vx, float vy, bool still) =>
        Assert.Equal(still, FollowedCorpses.LiesStill(corpse, vx, vy));

    [Theory]
    [InlineData("Corpse Tormented Trobbio(Clone)", "Air", false)]
    [InlineData("Corpse Tormented Trobbio(Clone)", "Interactable", true)]
    [InlineData("Corpse Coral Warrior Grey(Clone)", "Interactable", false)]
    public void Trobbios_farewell_is_each_games_own(string corpse, string state, bool alone) =>
        Assert.Equal(alone, FollowedCorpses.GoesAlone(corpse, state));

    [Theory]
    [InlineData("Coral Big Jellyfish", true)]
    [InlineData("Coral Big Jellyfish (1)", true)]
    [InlineData("Coral Swimmer Small", false)]
    public void Only_a_Big_Jellyfish_lets_enemies_out(string enemy, bool lets) =>
        Assert.Equal(lets, FollowedCorpses.LetsEnemiesOut(enemy));

    // 0.7.3: it throws nothing itself, so its ball had no follower and lay 3.5 to 8.4 units apart (loose_pieces, 2026-12-26)
    [Fact]
    public void A_pirate_Bombers_ball_has_a_follower() {
        Assert.True(FollowedCorpses.NeedsThrown("Bay Pirate Bomber"));
        Assert.True(FollowedCorpses.NeedsThrown("Bay Pirate Bomber (1)"));
        Assert.False(FollowedCorpses.NeedsThrown("Bay Pirate Crab"));
    }
}
