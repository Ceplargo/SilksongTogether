using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed copy given the scene host's state goes through the one-frame state that leads to it,
/// where that state plays the moment. The Bell Beast's DropBells (FSM Control): Air sends LAND below Ground Y to
/// Bounce Up, which plays the impact (AudioPlayRandom bell_impact_new_bell), sets the bell on the ground and its speed
/// up, and finishes into Bounce Air the same frame. The other games' copy stood on the floor above Ground Y, so its own
/// Air never landed, and Give set the host's Bounce Air straight from Air: no impact in 21 of 37 drops (Sounds A's
/// trace, 2026-12-07_130911-sweep). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class ThroughStates {
    /// <summary>Object name prefix, FSM, the copy's state ("*": any), the host's state given, the state to go through, and whether
    /// the host's state is given again by its next update (the state gone through does not finish into it the same
    /// frame).</summary>
    private static readonly (string Prefix, string Fsm, string From, string To, string Through, bool Again)[] Rows = [
        ("BoneBeast DropBell", "Control", "Air", "Bounce Air", "Bounce Up", false),
        // (0.7 looks) their fall starts in Drop, one frame between Antic and Air: it plays Pt Dust and Pt DustStart and
        // shows the bell. The copy's own Antic waits 1.25 s and the host's Air came after 1.17 to 1.24 s: no dust in 14 of
        // 14 drops (2026-12-16_203846-sweep)
        ("BoneBeast DropBell", "Control", "Antic", "Air", "Drop", false),
        // (0.7 sounds B, NOTES 1574) the Widow's diagonal shots (her harp's Spinner BellShot flings a bell down at 225 or
        // 315 degrees) land as the DropBells do: Launch Air sends LAND below Ground Y to Bounce, which plays the impact,
        // sets the bell on the ground and its speed up, and finishes into Air the same frame. The copy given Air from
        // Launch Air missed the impact in 21 of 129 landings (probe_harp_ring)
        ("Spinner AtkBell", "Control", "Launch Air", "Air", "Bounce", false),
        // (0.7 hits, NOTES 2687) the same shots start in Launch, which plays Pt Dust (its flying dust) and finishes into
        // Launch Air the same frame. A copy given Launch Air while still in Init, its first frame, flew without it: 3 of
        // 8 shots (2026-12-17_092516)
        ("Spinner AtkBell", "Control", "Init", "Launch Air", "Launch", false),
        // (0.7 sounds B, page v) the Bell Beast's AtkBells: Launched Up sends LAND at Ground Y to First Bounce, which plays
        // bell_ball_bounce, and goes on to In Air the next frame. Given In Air above the ground (the host's update before
        // its own landing), the copy landed in In Air and played Bounce's impact in its place, 0.042 s after the host's
        // ball bounce (a test PC's run 2026-12-08_221320, both bells)
        ("BoneBeast AtkBell", "Control", "Launched Up", "In Air", "First Bounce", false),
        // (0.7 sounds B, page v) at lag the host's First Bounce, In Air and landing again (Bounce: bell_impact_new_bell)
        // came 59 ms apart, inside one update: the copy given Bounce from Launched Up rang the impact and no ball bounce
        // (2026-12-09_033650, host first, lag 50: 1 of 16 lag Bursts). It goes through First Bounce, and the host's
        // next update, still Bounce, gives the impact from In Air
        ("BoneBeast AtkBell", "Control", "Launched Up", "Bounce", "First Bounce", true),
        // (0.7 sounds A, NOTES 1773) the Ant Trapper's barbs: Throw Out waits 0.75 s, then Set Effect plays
        // bone_crawler_spikes, spawns its Radial Burst Effect and finishes into Set the same frame. The other games' copy,
        // switched on by the follow after the host's left Dormant, ran its Throw Out late and was given Set from it: 1
        // of 24 spikes played there at lag 50 (2026-12-09_051053-sweep)
        ("Trapper Barb Trap", "Control", "Throw Out", "Set", "Set Effect", false),
        ("Intro Barb", "Control", "Throw Out", "Set", "Set Effect", false),
        // (0.7 sounds B) and one that landed inside a neighbour's blast: the host's Set lasted 0.01 s, so its update named
        // Antic (2026-12-17_104403-sweep-pair2, Intro Barb RB); the next update gives the Antic from Set
        ("Trapper Barb Trap", "Control", "Throw Out", "Antic", "Set Effect", true),
        ("Intro Barb", "Control", "Throw Out", "Antic", "Set Effect", true),
        // (0.7 sounds A, NOTES 1773) her ground spikes (Spike Traps): L, M or R -> Antic Sfx (bone_worm_antic_1) -> Antic
        // (0.75 s) -> Attack Sfx (spike_trap_new_spikes_rise) -> Spikes Up, each Sfx state one frame. The other games'
        // copy runs its own random Trap Pause, so the host's Antic or Spikes Up came while it was in another state: the
        // host's game played the sound just before either, wherever the copy was. Spike (1) only: each Sfx state plays
        // only if its Play Sfx is set, which the host's game has on that one alone (set from outside the FSM, and not
        // given here), so the other two went through and rang in the friend's (4 antics against 2, 2026-12-09_052749)
        ("Trapper Boss Spike (1)", "Control", "*", "Antic", "Antic Sfx", false),
        ("Trapper Boss Spike (1)", "Control", "*", "Spikes Up", "Attack Sfx", false),
        // (0.7.1 sounds B, S24) the Second Sentinel's shot hits a wall: Fly, Floor?, Wall End (its impact and a Small Shake)
        // and End in one frame. The copy, still flying, was given End and played neither (2026-12-19_034326-sweep)
        ("Song Knight Projectile", "Control", "Fly", "End", "Wall End", false),
        // (0.7.1 looks, NOTES 2976) Trobbio's bombs: Fling starts their flying loop (trobbios_projectile_fly_loop) and
        // finishes into Air the same frame. A throw whose message was lost is made from the next update, and given its
        // state while still in Init: three bombs flew silent (2026-12-20_030041-sweep, lag 50). A bounce goes out at
        // once, so that update often names one
        ("Trobbio Bomb", "Control", "Init", "Air", "Fling", false), ("Trobbio Bomb", "Control", "Init", "Floor", "Fling", false),
        ("Trobbio Bomb", "Control", "Init", "Wall L", "Fling", false), ("Trobbio Bomb", "Control", "Init", "Wall R", "Fling", false),
        ("Trobbio Cross Bomb", "Control", "Init", "Air", "Fling", false), ("Trobbio Cross Bomb", "Control", "Init", "Floor", "Fling", false),
        ("Trobbio Cross Bomb", "Control", "Init", "Wall L", "Fling", false), ("Trobbio Cross Bomb", "Control", "Init", "Wall R", "Fling", false),
        // (0.7.1 looks) his fireworks blow on the host's word (OwnPauses.Timer), through the one-frame state that says
        // whether the blast hurts: those lit at his death don't
        ("Flare Glitter ", "Control", "Antic", "Explode", "Damaging?", false),
        // (0.7.1 sounds B) a summoned fireball's shot: Fire Start, one frame, grows it from 0.81 to 0.91 to 1.25. A copy
        // given Fire from its own Fire Antic kept the small size, its blast's box too (2.7 or 2.9 against 4.0 units)
        ("Wisp Fireball(", "Control", "*", "Fire", "Fire Start", false),
        // (0.7.1 hits) the Roachkeeper Chef's blobs wait 0.2 s in Launch Pause, then Launch turns their damage and their
        // flying loop on. Beside a wall the host's is in Wall Bump before its update goes, and the copy given that from
        // Launch Pause flew without both: 6 of 10 (2026-12-23_082822 and _083132-sweep-pair2). Fall: the same, where
        // the update that names Launch is lost
        ("Chef Maggot Blob", "Control", "Launch Pause", "Wall Bump", "Launch", true),
        ("Chef Maggot Blob", "Control", "Launch Pause", "Fall", "Launch", true),
        // (0.7.3) the Blue Whale's vines, crushed as she comes within 7 units: Destroy takes the vine down and finishes the
        // same frame. The copy given Idle would keep it standing, hurting, for the rest of its 8 s
        ("Lifeblood Vines Parent", "Control", "Grow Regular", "Idle", "Destroy", false),
        ("Lifeblood Vines Parent", "Control", "Grow Alt", "Idle", "Destroy", false),
        // (0.7.3) the Blue Angel's floor: each break is one frame, with its sound, its dust and, at the roof, its shake. The
        // friend's lifted platforms went without one (NOTES 3741)
        ("Drop Plat ", "Control", "Drop", "Splash", "Break Prev", false),
        ("Drop Plat ", "Control", "Splash", "Inactive", "Break", false),
        ("Drop Plat ", "Control", "Lift", "Inactive", "Lift Break", false),
        // (0.7.3) a pirate cannon's ball that meets the sea: Water plays the splash and finishes into Explode the same frame.
        // Each game's waves stand elsewhere, so a copy was often still above them (AtSeaOnly: a burst in the air has none)
        ("Bay Pirate Cannonball", "Control", "Air", "Explode", "Water", false),
        // (0.7.3) Grand Mother Silk's floor spikes: Slam, one frame, plays their sound and shake and tilts them
        ("Spike Floor ", "Control", "Yank", "Spikes Out", "Slam", false),
        // (0.7.4) a Swamp Muckman's stake sticks in the ground in Stick, one frame: its sound, its shake, its hurt box off and
        // the layer a needle hits it on. The host's word came before the copy's own touch (2026-12-29_085222-sweep). Snapped,
        // its script picks at random between a break and a plain end: the host's pick is given again (Again). Left alone 6 s it
        // comes to that plain end too, silently (Proof)
        ("Swamp Stake Projectile", "Control", "Fly", "Stuck", "Stick", false),
        ("Swamp Stake Projectile", "Control", "Stuck", "Broken Cleanup", "Insta Break?", true),
        ("Swamp Stake Projectile", "Control", "Stuck", "Cleanup", "Insta Break?", true),
        // (0.7.4) a stuck pin or javelin breaks in Break, one frame: its splinters. Each game picks its own wait before it, so
        // the host's end came to a copy still stuck
        ("Pin Projectile", "Control", "Stick", "Deactivate", "Break", false),
        ("Song Reed Pin Projectile", "Javelin Control", "Stick", "Deactivate", "Break", false),
        ("Bone Hunter Javelin", "Javelin Control", "Stick", "Deactivate", "Break", false),
        ("Bone Hunter Chief Javelin", "Javelin Control", "Stick", "Deactivate", "Break", false)
    ];

    /// <summary>The state to set in place of <paramref name="to"/>, or null to set <paramref name="to"/> itself.</summary>
    public static string? Through(string name, string fsm, string from, string to) {
        foreach (var row in Rows) {
            if (name.StartsWith(row.Prefix, StringComparison.Ordinal) && fsm == row.Fsm && (row.From == "*" || from == row.From) &&
                to == row.To && Goes()) {
                return row.Through;
            }
        }

        return null;
    }

    /// <summary>Whether the host's state <paramref name="to"/>, set through another state, is given again by its next
    /// update.</summary>
    public static bool Again(string name, string fsm, string from, string to) {
        foreach (var row in Rows) {
            if (name.StartsWith(row.Prefix, StringComparison.Ordinal) && fsm == row.Fsm && (row.From == "*" || from == row.From) &&
                to == row.To) {
                return row.Again;
            }
        }

        return false;
    }

    /// <summary>(0.7.1 sounds B, S24) The part of the host's object that is on only if it went through
    /// <paramref name="through"/> itself, or null where the host's state alone says so. The Second Sentinel's shot goes from
    /// Fly to End by a wall, or by itself after 0.7 s in the air: only Wall End switches its Wall Break Effect on. (0.7.4) A
    /// Swamp Muckman's stake comes to Cleanup snapped, or by itself after 6 s: only a snap switches its Break Effect on.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a probe switches it off with a patch
    public static string? Proof(string name, string? through) =>
        through == "Wall End" && name.StartsWith("Song Knight Projectile", StringComparison.Ordinal) ? "Wall Break Effect" :
        through == "Insta Break?" && name.StartsWith("Swamp Stake Projectile", StringComparison.Ordinal) ? "Break Effect" : null;

    /// <summary>(0.7.3) Whether the copy goes through that state only with the host's object at the sea: a cannon's ball
    /// comes to Explode off a player, a needle or its fuse too.</summary>
    public static bool AtSeaOnly(string name, string? through) =>
        through == "Water" && name.StartsWith("Bay Pirate Cannonball", StringComparison.Ordinal);

    /// <summary>The sea's own tag, and how near it the host's object stands, in units: two games' waves differ by up to 1.
    /// </summary>
    public const string Sea = "Water Surface";
    public const float SeaReach = 1.5f;

    /// <summary>The switch a twin skips: the host's state is set straight again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Goes() => true;
}
