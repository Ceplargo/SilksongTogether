using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class FlungThrowsTests {
    // (0.7.3) the Bay's large gull flings a glob (FlingObjectsFromGlobalPool), each game its own
    [Fact]
    public void A_large_gulls_glob_is_followed() {
        Assert.True(FlungThrows.Has("Bay Gull Large (2)"));
        Assert.True(FlungThrows.ThrownBy("Bay Gull Large (2)", "Bay Gull Large (2)"));
        Assert.True(FlungThrows.IsFlungObject("Bay Gull Large (2)", "Bay Gull Glob(Clone)"));
        Assert.False(FlungThrows.Has("Bay Gull Small (2)"));
    }

    // the project, 2026-11-10 19:23: the Rock Roller's wish item falls and lands the same way in every game
    [Fact]
    public void A_rock_rollers_corpse_flings_its_wish_pickup() {
        Assert.True(FlungThrows.IsPickup("Rock Roller", "Corpse Rock Roller(Clone)", "Rock Roller_item_Rock Rollers"));
        Assert.False(FlungThrows.IsPickup("Rock Roller", "Corpse Rock Roller(Clone)", "Rock Roller Bomb(Clone)"));
        Assert.False(FlungThrows.IsPickup("Bone Goomba", "Corpse Rock Roller(Clone)", "Rock Roller_item_Rock Rollers"));
    }

    [Fact]
    public void A_pickup_kind_is_not_a_throws() {
        Assert.True(FlungThrows.IsPickupKind(FlungThrows.PickupKind));
        Assert.False(FlungThrows.IsPickupKind(0));
    }

    [Fact]
    public void The_hosts_pickup_coming_first_waits_for_this_games() {
        var pairs = new PickupPairs<string>();
        Assert.Null(pairs.Host(7));
        Assert.Equal((byte) 7, pairs.Own("own"));
    }

    [Fact]
    public void This_games_pickup_coming_first_waits_for_the_hosts() {
        var pairs = new PickupPairs<string>();
        Assert.Null(pairs.Own("first"));
        Assert.Null(pairs.Own("second"));
        Assert.Equal("first", pairs.Host(3));
        Assert.Equal("second", pairs.Host(4));
        Assert.Null(pairs.Host(5));
    }

    // the scene host left before its pickup's number came (Bone_07): this game's own, held back, is its own again
    [Fact]
    public void A_hand_over_gives_back_this_games_unpaired_pickups() {
        var pairs = new PickupPairs<string>();
        Assert.Null(pairs.Own("held"));
        Assert.Equal(["held"], pairs.Clear());
        Assert.Empty(pairs.Clear());
        Assert.Null(pairs.Host(2));
        Assert.Empty(pairs.Clear());
        Assert.Null(pairs.Own("after"));
    }

    // rag_drop: a Pilgrim's rag is the scene host's roll in every game; a Rock Roller's bombs are not drops
    [Fact]
    public void The_Marrows_Pilgrims_drops_are_followed() {
        Assert.True(FlungThrows.DropsFollowed("Pilgrim 01"));
        Assert.True(FlungThrows.DropsFollowed("Pilgrim Fly"));
        Assert.False(FlungThrows.DropsFollowed("Rock Roller"));
        Assert.True(FlungThrows.IsDropKind(FlungThrows.DropKind));
        Assert.False(FlungThrows.IsDropKind(FlungThrows.PickupKind));
    }

    // the project 22:07: only item drops go out; a rosary or shell shard fling stays each game's own
    [Fact]
    public void A_money_fling_sends_nothing() {
        Assert.False(FlungThrows.SendsFling(false, null));
        Assert.False(FlungThrows.SendsFling(false, 0));
        Assert.False(FlungThrows.SendsFling(true, null));
        Assert.True(FlungThrows.SendsFling(true, 2));
    }

    [Fact]
    public void A_drops_index_runs_across_its_groups_and_back() {
        string[][] table = [["Shell Shard"], ["Rosary", "Pilgrim Rag"]];
        Assert.Equal((byte) 2, FlungThrows.DropIndex(table, d => d == "Pilgrim Rag"));
        Assert.Equal("Pilgrim Rag", FlungThrows.DropAt(table, 2));
        Assert.Null(FlungThrows.DropIndex(table, d => d == "Mossberry"));
        Assert.Null(FlungThrows.DropAt(table, 3));
    }

    [Fact]
    public void The_Widows_slashes_fling_her_bells() {
        Assert.True(FlungThrows.Has("Spinner Boss"));
        Assert.Equal("Spinner AtkBell", FlungThrows.Flung("Spinner Boss"));
    }

    [Fact]
    public void Both_her_vertical_slashes_are_her_throws() {
        Assert.True(FlungThrows.ThrownBy("Spinner Boss", "Spinner_vertical_slash_long_new(Clone)"));
        Assert.True(FlungThrows.ThrownBy("Spinner Boss", "Spinner_vertical_slash(Clone)"));
    }

    [Fact]
    public void Her_harp_shots_are_her_throws_too() {
        // each shot moves to a random place before it flings its bell (Pos L/R: RandomFloat, SetPosition)
        Assert.True(FlungThrows.ThrownBy("Spinner Boss", "Spinner BellShot 1"));
        Assert.True(FlungThrows.ThrownBy("Spinner Boss", "Spinner BellShot 2"));
    }

    [Fact]
    public void Other_objects_and_enemies_are_not() {
        Assert.False(FlungThrows.ThrownBy("Spinner Boss", "Spinner Boss"));
        Assert.False(FlungThrows.ThrownBy("Bone Beast", "Spinner_vertical_slash(Clone)"));
        Assert.False(FlungThrows.Has("Bone Beast"));
        Assert.Null(FlungThrows.Flung("Bone Beast"));
    }

    [Fact]
    public void The_Last_Judges_charge_drops_her_bombs() {
        // her Charge spawns one at her Bomb Point, then one every 0.2 s (SpawnObjectFromGlobalPoolOverTime)
        Assert.True(FlungThrows.Has("Last Judge"));
        Assert.Equal("Last Judge Charge Bomb", FlungThrows.Flung("Last Judge"));
        Assert.True(FlungThrows.ThrownBy("Last Judge", "Last Judge"));
    }

    [Fact]
    public void Only_what_is_flung_is_followed() {
        Assert.True(FlungThrows.IsFlungObject("Last Judge", "Last Judge Charge Bomb(Clone)"));
        Assert.True(FlungThrows.IsFlungObject("Spinner Boss", "Spinner AtkBell(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Last Judge", "Last Judge Stomp Wave(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Bone Beast", "Last Judge Charge Bomb(Clone)"));
    }

    [Fact]
    public void A_throw_gets_one_copy_until_the_host_ends_it() {
        // the Last Judge's bomb copy recycled itself before the host's did; the next update still listed the host's,
        // and a second copy put straight into its flare hurt for 0.5 s where the host's game had none (NOTES 339)
        Assert.True(FlungThrows.NeedsCopy(hasCopy: false, copiedBefore: false));
        Assert.False(FlungThrows.NeedsCopy(hasCopy: false, copiedBefore: true));
        Assert.False(FlungThrows.NeedsCopy(hasCopy: true, copiedBefore: true));
    }

    [Fact]
    public void A_Rock_Rollers_corpse_throws_its_death_bombs() {
        // its Control FSM's Explode: 3 times SpawnObjectFromGlobalPool, then SetVelocity2d at a random speed
        Assert.True(FlungThrows.Has("Rock Roller"));
        Assert.Equal("Rock Roller Bomb", FlungThrows.Flung("Rock Roller"));
        Assert.True(FlungThrows.ThrownBy("Rock Roller", "Corpse Rock Roller(Clone)"));
        Assert.True(FlungThrows.IsFlungObject("Rock Roller", "Rock Roller Bomb(Clone)"));
    }

    [Fact]
    public void A_living_Rock_Rollers_own_bombs_stay_its_throws() {
        // its fight throws spawn the same bomb from its own FSM: followed by number, not as flung
        Assert.False(FlungThrows.ThrownBy("Rock Roller", "Rock Roller"));
        Assert.False(FlungThrows.ThrownBy("Rock Roller", "Rock Roller(Clone)"));
    }

    [Fact]
    public void Only_the_marker_says_flung() {
        Assert.True(FlungThrows.IsFlung(FlungThrows.Marker));
        Assert.False(FlungThrows.IsFlung(255));
        Assert.False(FlungThrows.IsFlung(0));
    }

    // 0.6 enemies A, Task 4 (NOTES 951): the Lightbearer's globe broke on one game's own player and flew on in the other's
    [Fact]
    public void A_numbered_lightbearer_flings_its_globe() {
        Assert.True(FlungThrows.Has("Lightbearer (1)"));
        Assert.True(FlungThrows.Has("Lightbearer(Clone)"));
        Assert.True(FlungThrows.Has("Lightbearer (2)(Clone)"));
        Assert.Equal("Lightbearer Globe Projectile", FlungThrows.Flung("Lightbearer (3)"));
        Assert.True(FlungThrows.ThrownBy("Lightbearer (4)", "Lightbearer (4)"));
        Assert.True(FlungThrows.IsFlungObject("Lightbearer (1)", "Lightbearer Globe Projectile(Clone)"));
    }

    // 0.6 enemies B (NOTES 1244): the Bell Eater's spits fling shots at random speeds every 0.1 to 0.2 s, each game its
    // own, so the friend's flew 6 to 9 units from the host's 1 s on (NOTES 1098)
    [Fact]
    public void The_bell_eaters_head_flings_its_shots() {
        Assert.True(FlungThrows.Has("Giant Centipede Head"));
        Assert.True(FlungThrows.ThrownBy("Giant Centipede Head", "Giant Centipede Head"));
        Assert.True(FlungThrows.IsFlungObject("Giant Centipede Head", "Shot Giant Centipede(Clone)"));
        Assert.False(FlungThrows.Has("Giant Centipede Butt"));
    }

    // 0.6 world A (NOTES 1098 item 3, NOTES 1260): Plasmified Zango (Blue Assistant) flings Lifeblood Projectiles at
    // random speeds (FlingObjectsFromGlobalPoolVelTime); each game flung its own, 19.1 units apart after 1 s
    [Fact]
    public void Plasmified_zango_flings_its_lifeblood_projectiles() {
        Assert.True(FlungThrows.Has("Blue Assistant"));
        Assert.True(FlungThrows.Has("Blue Assistant(Clone)"));
        Assert.True(FlungThrows.ThrownBy("Blue Assistant(Clone)", "Blue Assistant(Clone)"));
        Assert.True(FlungThrows.IsFlungObject("Blue Assistant", "Lifeblood Projectile(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Blue Assistant", "Lightbearer Globe Projectile(Clone)"));
    }

    // 0.6 enemies B (NOTES 1246): the Black Thread World's Crawlspace turrets fling three Lifeblood Projectiles every
    // 0.3 s (FlingObjectsFromGlobalPoolVelTime), each game its own, up to 7 units apart 1 s on in every order
    [Fact]
    public void The_blue_turret_flings_its_lifeblood_projectiles() {
        Assert.True(FlungThrows.Has("Bone Worm BlueTurret"));
        Assert.True(FlungThrows.Has("Bone Worm BlueTurret (1)"));
        Assert.True(FlungThrows.ThrownBy("Bone Worm BlueTurret (1)", "Bone Worm BlueTurret (1)"));
        Assert.True(FlungThrows.IsFlungObject("Bone Worm BlueTurret", "Lifeblood Projectile(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Bone Worm BlueTurret", "Shot Giant Centipede(Clone)"));
    }

    // 0.6 enemies B, Task 10 Step 1a: Lost Lace's Summon Bullets each fling an Abyss Bullet (FlingObjectsFromGlobalPool),
    // each game its own: one that burst on the host's hero flew on to the floor in the friend's game (4 of 24, 1.2 to
    // 1.9 units apart), and 3 burst in the friend's game alone
    // 0.6 enemies B, Task 10 Step 1a: Memory_Coral_Tower's Coral Bubble Brute flings Coral Bubbles at random speeds and
    // angles, each game its own: 14 to 18.5 units apart 1 s on in every order
    [Fact]
    public void The_bubble_brute_flings_its_bubbles() {
        Assert.True(FlungThrows.Has("Coral Bubble Brute"));
        Assert.True(FlungThrows.Has("Coral Bubble Brute(Clone)"));
        Assert.True(FlungThrows.ThrownBy("Coral Bubble Brute", "Coral Bubble Brute(Clone)"));
        Assert.True(FlungThrows.IsFlungObject("Coral Bubble Brute", "Coral Bubble(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Coral Bubble Brute", "Lifeblood Projectile(Clone)"));
    }

    // 0.6 enemies B, Task 10 Step 1a: the room has three brutes, and by name alone every brute's bubbles went to the
    // first, out of the fight (probe f3a870a: flung by #624972, tracked on #624932, not active)
    [Fact]
    public void A_flung_object_goes_to_the_enemy_that_threw_it() {
        Assert.Equal(1, FlungThrows.Owner([(true, false), (true, true), (true, false)]));
        Assert.Equal(0, FlungThrows.Owner([(true, false), (true, false)]));
        Assert.Equal(1, FlungThrows.Owner([(false, true), (true, false)]));
        Assert.Equal(-1, FlungThrows.Owner([(false, true)]));
        Assert.Equal(-1, FlungThrows.Owner([]));
    }

    [Fact]
    public void Lost_laces_summon_bullets_fling_her_abyss_bullets() {
        Assert.True(FlungThrows.Has("Lost Lace Boss"));
        Assert.True(FlungThrows.Has("Lost Lace Boss(Clone)"));
        Assert.True(FlungThrows.ThrownBy("Lost Lace Boss(Clone)", "Lost Lace Summon Bullet(Clone)"));
        Assert.False(FlungThrows.ThrownBy("Lost Lace Boss", "Lost Lace Boss"));
        Assert.True(FlungThrows.IsFlungObject("Lost Lace Boss", "Abyss Bullet(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Lost Lace Boss", "Lost Lace Summon Bullet(Clone)"));
    }

    // 0.6 world A (NOTES 1270): Dust_02's Roachfeeder Short throws a Caltrop Ball that breaks in step in both games,
    // and its Break flings two Caltrops (FlingObjectsFromGlobalPool, random speed), each game its own: up to about
    // 20 units apart 1.5 s on, each a hurt box for about 9.5 s
    [Fact]
    public void The_roachfeeders_caltrop_ball_flings_its_caltrops() {
        Assert.True(FlungThrows.Has("Roachfeeder Short"));
        Assert.True(FlungThrows.Has("Roachfeeder Short(Clone)"));
        Assert.True(FlungThrows.ThrownBy("Roachfeeder Short", "Caltrop Ball(Clone)"));
        Assert.True(FlungThrows.IsFlungObject("Roachfeeder Short", "Caltrop(Clone)"));
        // the ball is its own throw (a spawn, not a fling of a throw): the Roachfeeder is no thrower of its table entry
        Assert.False(FlungThrows.ThrownBy("Roachfeeder Short", "Roachfeeder Short"));
    }

    // 0.6 enemies B, Task 11 Step 4: Tormented Trobbio's Tornado state and his tornadoes drop Delayed Pop Explosions on
    // a timer (SpawnObjectFromGlobalPoolOverTime), each game its own: a state the host left 0.01 s after a pop gave the
    // friend's game none (Library_13, run 2026-12-05_071723-sweep-pair2), under lag one more
    [Fact]
    public void Tormented_trobbio_and_his_tornadoes_drop_his_pops() {
        Assert.True(FlungThrows.Has("Tormented Trobbio"));
        Assert.True(FlungThrows.Has("Tormented Trobbio(Clone)"));
        Assert.True(FlungThrows.ThrownBy("Tormented Trobbio", "Tormented Trobbio"));
        Assert.True(FlungThrows.ThrownBy("Tormented Trobbio(Clone)", "Tormented Trobbio Tornado(Clone)"));
        Assert.True(FlungThrows.IsFlungObject("Tormented Trobbio", "Delayed Pop Explosion Trobbio(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Tormented Trobbio", "Trobbio Cross Bomb(Clone)"));
        Assert.False(FlungThrows.Has("Trobbio"));  // the first fight's Trobbio has no tornado pops
    }

    [Fact]
    public void A_name_only_like_a_listed_enemy_is_not_one() {
        Assert.False(FlungThrows.Has("Lightbearer Globe Projectile"));
        Assert.False(FlungThrows.Has("Lightbearer (x)"));
        Assert.False(FlungThrows.Has("Rock Roller Bomb"));
        Assert.True(FlungThrows.Has("Rock Roller"));
        Assert.True(FlungThrows.Has("Last Judge(Clone)"));
    }
}
