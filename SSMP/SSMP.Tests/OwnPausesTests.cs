using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class OwnPausesTests {
    [Theory]
    [InlineData("Trapper Boss Spike")]
    [InlineData("Trapper Boss Spike (2)")]
    public void A_ground_spike_waits_in_idle_for_the_hosts_word(string name) {
        // (0.7 sounds B) its own random pause ended first: up to 0.17 s before the host's (2026-12-17_104820-sweep-pair2)
        Assert.Equal("Idle", OwnPauses.Waits("Trap Pause", name, "Control"));
    }

    [Fact]
    public void Silks_floor_spikes_wait_in_idle_for_the_hosts_word() {
        // (0.7.3) each game drew its own 0 to 0.3 s in Attack Delay
        Assert.True(OwnPauses.IsPause("Attack Delay"));
        Assert.Equal("Idle", OwnPauses.Waits("Attack Delay", "Spike Floor 3", "Control"));
        Assert.Null(OwnPauses.Waits("Attack Delay", "Trapper Boss Spike", "Control"));
        Assert.Null(OwnPauses.Waits("Trap Pause", "Spike Floor 3", "Control"));
    }

    // (0.7.3) given Attack Delay itself, a floor ran it for the one frame until it was put back to Idle, and a wait shorter
    // than that frame rose 0.13 s before the host's (2026-12-27_070129-sweep, 1 of 11 rises)
    [Fact]
    public void A_floor_given_its_delay_is_given_idle() {
        Assert.Equal("Idle", OwnPauses.Gives("Attack Delay", "Spike Floor 6", "Control"));
        Assert.Equal("Antic", OwnPauses.Gives("Antic", "Spike Floor 6", "Control"));
        Assert.Equal("Attack Delay", OwnPauses.Gives("Attack Delay", "Silk Boss", "Control"));
    }

    // the Blue Whale's vines draw 0.01 to 0.5 s, so theirs can be over in that frame too; the Trapper's spikes 0.35 to 0.65
    [Theory]
    [InlineData("Pause", "Lifeblood Vines Parent (2)")]
    [InlineData("Pause 2", "Lifeblood Vines Parent")]
    [InlineData("Trap Pause", "Trapper Boss Spike (1)")]
    public void Every_held_pause_is_given_as_idle(string pause, string name) {
        Assert.Equal("Idle", OwnPauses.Gives(pause, name, "Control"));
        Assert.Equal(pause, OwnPauses.Gives(pause, "Silk Boss", "Control"));
    }

    // 0.7.1 looks: the slow motion of his death reached the friend's game 18 ms later than the firework had, and its blast
    // came 0.48 s before the host's (2026-12-20_050701-sweep); the 1.15 s are the Antic's own
    [Fact]
    public void A_firework_blows_on_the_hosts_word() {
        Assert.Equal(0.15f, OwnPauses.Timer("Antic", "Flare Glitter 4", "Control", "Antic", 1.1f, 1.15f), 3);
        Assert.Equal(0.15f, OwnPauses.Timer("Antic", "Flare Glitter 1", "Control", "Init", 1.1f, 1.15f), 3);
        Assert.Equal(0.1f, OwnPauses.Timer("Antic", "Flare Glitter 4", "Control", "Antic", 0.1f, 1.15f), 3);
    }

    [Fact]
    public void A_firework_blows_through_the_state_that_says_if_it_hurts() {
        Assert.Equal("Damaging?", ThroughStates.Through("Flare Glitter 4", "Control", "Antic", "Explode"));
        Assert.Null(ThroughStates.Through("Flare Glitter 4", "Control", "Init", "Antic"));
    }

    // 0.7.1 looks: the friend's game hung 0.29 s as a bomb's warning came: the frame's time ran off the 0.75 s at once, and
    // it blew 0.23 s before the host's (local/bomb-stall-fix-01.log, throw 5)
    [Theory]
    [InlineData("Trobbio Bomb(Clone)")]
    [InlineData("Trobbio Cross Bomb(Clone)")]
    public void A_bomb_blows_on_the_hosts_word(string name) {
        Assert.Equal(0f, OwnPauses.Timer("Antic", name, "Control", "Antic", 0.3f, 0.75f));
        Assert.Equal(0.3f, OwnPauses.Timer("Antic", name, "Control", "Explode", 0.3f, 0.75f));
    }

    // 0.7.3: a pirate cannon's ball bursts 2 s after its last touch. A copy that missed one of the host's burst 0.55 to
    // 0.95 s early (Bay_Fort_03, 2026-12-26_183100-enemies-pair2: 4 of 10)
    [Fact]
    public void A_cannonball_in_the_air_bursts_on_the_hosts_word() {
        Assert.Equal(1f, OwnPauses.Timer("Air", "Bay Pirate Cannonball(Clone)", "Control", "Air", 1.9f, 2f), 3);
        Assert.Equal(0.4f, OwnPauses.Timer("Air", "Bay Pirate Cannonball(Clone)", "Control", "Air", 0.4f, 2f), 3);
        Assert.Equal(1.9f, OwnPauses.Timer("Air", "Bay Pirate Cannonball(Clone)", "Control", "Explode", 1.9f, 2f), 3);
        Assert.Equal(1.9f, OwnPauses.Timer("Air", "Trobbio Bomb(Clone)", "Control", "Air", 1.9f, 2f), 3);
    }

    [Theory]
    [InlineData("Antic", "Flare Glitter 4", "Explode")] // the host's has blown
    [InlineData("Explode", "Flare Glitter 4", "Explode")]
    [InlineData("Antic", "Giant Centipede Bomb(Clone)", "Antic")]
    public void Other_waits_run_on(string state, string name, string host) =>
        Assert.Equal(1.1f, OwnPauses.Timer(state, name, "Control", host, 1.1f, 1.15f));

    // 0.7.1 sounds B: each game drew the summoned fireball's wait itself (0.75 to 1.2 s), and a copy with the shorter one
    // shot up to 0.4 s before the host's, then once more with it (2026-12-21_163924-sweep-pair4, _164116-sweep-pair4)
    [Theory]
    [InlineData("Fly Start")]
    [InlineData("Follow Hero")]
    [InlineData("Request Attack")]
    public void A_summoned_fireball_fires_on_the_hosts_word(string host) {
        Assert.Equal(0.2f, OwnPauses.Timer("Follow Hero", "Wisp Fireball(Clone)", "Control", host, 1.1f, 1.2f), 3);
        Assert.Equal(0f, OwnPauses.Timer("Follow Hero", "Wisp Fireball(Clone)", "Control", host, 0.7f, 0.75f));
        Assert.Equal(0.1f, OwnPauses.Timer("Follow Hero", "Wisp Fireball(Clone)", "Control", host, 0.1f, 1.2f), 3);
    }

    // the state between grows it to its shot's size: 2 of 6 fights had a copy's blast 2.7 or 2.9 wide against the host's 4.0
    // (2026-12-21_170419-sweep-pair4, _170944-sweep-pair4)
    [Theory]
    [InlineData("Fire Antic")]
    [InlineData("Follow Hero")]
    public void A_fireball_grows_before_its_shot(string from) {
        Assert.Equal("Fire Start", ThroughStates.Through("Wisp Fireball(Clone)", "Control", from, "Fire"));
        Assert.Null(ThroughStates.Through("Wisp Fireball(Clone)", "Control", from, "Fire Antic"));
        Assert.Null(ThroughStates.Through("Wisp Fireball Light(Clone)", "Control", from, "Fire"));
    }

    [Theory]
    [InlineData("Follow Hero", "Wisp Fireball(Clone)", "Fire Antic")] // the host's is on its way
    [InlineData("Follow Hero", "Wisp Fireball(Clone)", "Dissipate")]
    [InlineData("Fly Start", "Wisp Fireball(Clone)", "Fly Start")]
    [InlineData("Follow Hero", "Wisp Fireball Light(Clone)", "Follow Hero")]
    [InlineData("Follow Hero", "Flare Glitter 4", "Follow Hero")]
    public void A_fireballs_other_waits_run_on(string state, string name, string host) =>
        Assert.Equal(1.1f, OwnPauses.Timer(state, name, "Control", host, 1.1f, 1.2f));

    // 0.7.1 sounds B: Palestag throws four lilypads at once and each waits a random 0 to 0.25 s before it rises. Each game
    // drew its own, so they bunched up differently and the sound's cooldown dropped other ones (2026-12-22_021416-sweep-pair4)
    [Theory]
    [InlineData("Init")]
    [InlineData("Pause")] // its first frame
    public void Palestags_lilypad_rises_on_the_hosts_word(string host) {
        Assert.Equal(0f, OwnPauses.Timer("Init", "Cloverstag White Sickle(Clone)", "Control", host, 0.04f, 0.05f));
        Assert.Equal(0f, OwnPauses.Timer("Init", "Cloverstag White Sickle(Clone)", "Control", host, 0.2f, 0.25f));
    }

    [Theory]
    [InlineData("Init", "Cloverstag White Sickle(Clone)", "Summon Up")] // the host's has risen
    [InlineData("Init", "Cloverstag White Sickle(Clone)", "Recycle")]
    [InlineData("Fly Pause", "Cloverstag White Sickle(Clone)", "Fly Pause")]
    [InlineData("Init", "Flare Glitter 4", "Init")]
    public void Palestags_other_waits_run_on(string state, string name, string host) =>
        Assert.Equal(0.2f, OwnPauses.Timer(state, name, "Control", host, 0.2f, 0.25f));

    [Fact]
    public void Its_rise_and_other_objects_are_left_alone() {
        foreach (var state in new[] { "Idle", "Antic Sfx", "Antic", "Attack Sfx", "Spikes Up", "Retract", null }) {
            Assert.Null(OwnPauses.Waits(state, "Trapper Boss Spike (1)", "Control"));
        }

        Assert.Null(OwnPauses.Waits("Trap Pause", "Trapper Barb Trap (1)", "Control"));
        Assert.Null(OwnPauses.Waits("Trap Pause", "Trapper Boss Spike", "Other"));
    }

    // 0.7.3 network: each game drew the kelp Hulk's bomb's first wait itself (0.1 to 1.1 s): 10 of 31 formed early in the
    // friend's game, by up to 0.77 s, and hurt that much sooner (2026-12-26_053051-sweep)
    [Fact]
    public void A_kelp_hulks_bomb_forms_on_the_hosts_word() {
        Assert.Equal(0.1f, OwnPauses.Timer("Init", "Bay Kelp Jelly Bomb(Clone)", "Control", "Init", 1.05f, 1.1f), 3);
        Assert.Equal(0f, OwnPauses.Timer("Init", "Bay Kelp Jelly Bomb(Clone)", "Control", "Init", 0.1f, 0.12f));
        Assert.Equal(0.1f, OwnPauses.Timer("Init", "Bay Kelp Jelly Bomb(Clone)", "Control", "Spawn Effect", 0.1f, 0.12f));
    }
}
