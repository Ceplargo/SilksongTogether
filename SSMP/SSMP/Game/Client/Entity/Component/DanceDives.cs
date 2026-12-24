using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 hits, NOTES 2835) The Cogwork Dancers' dives. Their arena (Dancer Control) sends both dancers off screen
/// and sets off one of six patterns, its dives shuffled. No entity, so each game's own arena picked: the friend got other
/// dives at other times, which hurt and which nobody else saw. Now the other games hold their patterns' picks
/// (<see cref="StagePicks.Senders"/>) and the dives are followed as stage objects, so they come in the scene host's
/// order, after the dancers they follow, whose leaving comes the same way. Unity-free, so it is tested without the game.
/// </summary>
internal static class DanceDives {
    /// <summary>The dancer whose game's follow carries the dives.</summary>
    public const string Dancer = "Dancer A";

    /// <summary>
    /// The scene of these: the Clover Dancers have the same names, and their own dives (<see cref="StageOf"/>).
    /// </summary>
    public const string Scene = "Cog_Dancers_boss";

    /// <summary>The patterns, each a pool of dives and the FSM that shuffles them and sets them off.</summary>
    public static readonly string[] Patterns = [
        "Dive Patterns/Ptn Set 1/Pattern 1", "Dive Patterns/Ptn Set 1/Pattern 2",
        "Dive Patterns/Ptn Set 2/Pattern 3", "Dive Patterns/Ptn Set 2/Pattern 4",
        "Dive Patterns/Ptn Set 3/Pattern 5", "Dive Patterns/Ptn Set 3/Pattern 6"
    ];

    /// <summary>
    /// (NOTES 3029) The Clover Dancers' dives, shared between the two: 82 are more than one dancer's follow has numbers for.
    /// </summary>
    public static readonly (string Stage, string[] Patterns)[] Clover = [
        ("Clover Dancer A", ["Dive Patterns/Ptn Set 1/Pattern 1", "Dive Patterns/Ptn Set 1/Pattern 2",
            "Dive Patterns/Ptn Set 2/Pattern 1", "Dive Patterns/Ptn Set 2/Pattern 2",
            "Dive Patterns/Ptn Set 3/Pattern 1", "Dive Patterns/Ptn Set 3/Pattern 2"]),
        ("Clover Dancer B", ["Dive Patterns/Ptn Set 4/Pattern 1", "Dive Patterns/Ptn Set 4/Pattern 2",
            "Dive Patterns/Ptn Set 5/Pattern 1", "Dive Patterns/Ptn Set 5/Pattern 2"])
    ];

    /// <summary>The name this enemy's stage goes by: its own, but a Clover Dancer's, who is named as a Cogwork one.</summary>
    public static string StageOf(string enemy, string scene) =>
        scene == "Clover_10" && enemy is (Dancer or "Dancer B") && FollowsClover() ? "Clover " + enemy : enemy;

    /// <summary>The switch the Clover dives' twin skips: each game's own dives there, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsClover() => true;

    /// <summary>Whether this stage is held and followed in this scene: every one but a Cogwork dancer's elsewhere.</summary>
    public static bool Follows(string enemy, string scene) => enemy != Dancer || scene == Scene && FollowsDives();

    /// <summary>The switch the dives' twin skips (a skipped bool method returns false): each game's own dives, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsDives() => true;

    private static readonly string[] DiveNames = ["cog_dancer_fast_charge", "clover_dancer_fast_charge"];

    /// <summary>
    /// Whether this copy's parts are its own animation's alone, on from its start as the host's are: the follow set them
    /// as the host's last word said, a moment behind, and the animation set them back, a voice at each of the 3 or so.
    /// </summary>
    public static bool OwnParts(string name) => IsDive(name) && PlaysOwn();

    public static bool IsDive(string name) =>
        System.Array.Exists(DiveNames, dive => name == dive || name.StartsWith(dive + " ("));

    /// <summary>
    /// Whether one that ended here stays off till the scene host's word says it is off, with no grace (as
    /// <see cref="StageEnds.StaysOut"/>): with the room's game cut off in a dive, its last word had the dives out for the
    /// 5 s to the takeover, and each was set off twice more, every 2.2 s. Not inlined: the twin skips it (false).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DivesOnce(string name) => IsDive(name);

    /// <summary>The switch that part's twin skips: the parts follow the scene host's word, as any copy's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlaysOwn() => true;

    /// <summary>The arena, and its state that starts a combo: the ring and glow the blade ball comes out of, and their
    /// sound. Each game's own arena showed them, at its own combos (NOTES 2990).</summary>
    public const string Arena = "Dancer Control", Combo = "Combo Look";

    /// <summary>A dancer's dash, whose dust ends as it does.</summary>
    public const string Dash = "Dash v2";

    /// <summary>The switch the dust's twin skips: a copy's dust blows on after its dash, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EndsDust() => true;

    /// <summary>The switch the beat's twin skips: each game's own timer and voices, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsBeat() => true;

    /// <summary>The switch the ring's twin skips: each game's own arena shows it, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsRing() => true;

    /// <summary>(0.7.1 sounds B) Whether this room's arena shows a combo's ring, glow and sound as the room's dancers
    /// start it (DanceArena.OnState), its own held (StagePicks): the Clover Dancers' arena is the same, and each game's
    /// own showed it at its own combos (NOTES 1244).</summary>
    public static bool RingsIn(string scene) => scene == Scene || scene == "Clover_10" && FollowsCloverRing();

    /// <summary>The switch the Clover ring's twin skips: each game's own arena shows it there, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsCloverRing() => true;

    /// <summary>The pendulum's states a beat moves on, in their order.</summary>
    private static readonly string[] Swings = ["Swing R In", "Swing R Out", "Swing L In", "Swing L Out"];

    /// <summary>
    /// Whether the room's beat is one this game's own timer already had: its pendulum stands where the room's does. The
    /// time alone cannot say: a hit that lands pauses one game, for over half a beat with two in a row. It rests (a phase's
    /// end) from Swing R In; at rest here it says nothing and the time does.
    /// </summary>
    public static bool HadBeat(string own, string room, float since, float beat) =>
        System.Array.IndexOf(Swings, own) < 0 ? since < beat / 2 :
        System.Array.IndexOf(Swings, room) >= 0 ? own == room :
        room.StartsWith("Reset") ? own == "Swing R In" : since < beat / 2;

    /// <summary>How many beats more bring this game's pendulum to the room's swing: none while either is at rest.</summary>
    public static int Behind(string own, string room) {
        int from = System.Array.IndexOf(Swings, own), to = System.Array.IndexOf(Swings, room);
        if (own == "Reset Beat") return to + 1; // the next beat starts it at Swing R In
        return from < 0 || to < 0 ? 0 : (to - from + Swings.Length) % Swings.Length;
    }

    /// <summary>
    /// The word that takes this game's pendulum into or out of its rest at a phase's end, as the room's is, or null. Each
    /// arena says it as its own dancers are back, and one a moment after the beat missed a whole swing.
    /// </summary>
    public static string? Rest(string own, string room) =>
        own == "Reset Pause" && (room == "Reset Beat" || System.Array.IndexOf(Swings, room) >= 0) ? "RESTART" :
        own == "Swing R In" && room.StartsWith("Reset") ? "RESET" : null;

    /// <summary>Whether the arena waits for a phase's first beat, which starts the phase and its music (Wait to Wait 4).</summary>
    public static bool Waits(string arena) => arena.StartsWith("Wait") && arena != "Wait For Dancer";

    /// <summary>
    /// Whether the room's arena has started a phase this one has not, by their Music Controls' states: only then does this
    /// one's wait end. Which beat that is the time cannot say: the room's dancers land a moment after the beat before it
    /// and its intro ends 0.01 s before it, and this game's dancers come a little sooner or later than that.
    /// </summary>
    public static bool Starts(string own, string room) => room.StartsWith("P") && own != room;

    /// <summary>The clip of a dive's voice, the same in every game: by the room's number for this run of dives, the dive's
    /// own number and which of its parts speaks. A pattern's dives differ, as the game's table does not repeat itself.</summary>
    public static int Voice(byte seed, string dive, string part, int count) {
        int at = dive.IndexOf('('), number = 0, turn = 0;
        for (var i = at + 1; at >= 0 && i < dive.Length && char.IsDigit(dive[i]); i++) number = number * 10 + dive[i] - '0';
        foreach (var c in part) turn += c;
        return (seed + 5 * number + turn) % count;
    }

    /// <summary>Whether this Translate is a dancer's drop as the two meet, right after a SetPosition that is copied: without
    /// it the copy stood 0.5 too high for a frame.</summary>
    public static bool Drops(string enemy, string state) =>
        state == "Catch" && (enemy.StartsWith("Dancer A") || enemy.StartsWith("Dancer B")) && CopiesDrop();

    /// <summary>The switch the drop's twin skips: the copy waits for the next place sent, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CopiesDrop() => true;

    /// <summary>Whether a game that takes this room's fight over calls in a dancer left off screen and sets a standing
    /// arena going (<see cref="BackOf"/>, <see cref="GoesOn"/>): both rooms' dancers leave for their dives.</summary>
    public static bool CallsIn(string scene) => scene == Scene || scene == "Clover_10" && CallsInClover();

    /// <summary>The switch the Clover Dancers' twin skips: their fight stands still after such a takeover, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CallsInClover() => true;

    /// <summary>What a game that has just taken the fight over does about a dancer.</summary>
    public enum Back {
        /// <summary>On screen: nothing more to watch.</summary>
        Done,

        /// <summary>Leaving, or off screen with this game's arena in its own dive, which calls it in: look again.</summary>
        Wait,

        /// <summary>Off screen with no dive here to call it in: it is called in now.</summary>
        CallIn
    }

    /// <summary>
    /// That, by the dancer's state (the last scene host's) and this game's arena's, which went its own way: taken over
    /// mid-dive, a dancer waits off screen for TELE IN, its one event there, and an arena in another move never sends it.
    /// A Clover Dancer waits in Out 2, and her arena has one beat more (Dive End Beat) before it calls her in.
    /// </summary>
    public static Back BackOf(string dancer, string arena) => dancer switch {
        "Out" or "Out 2" => arena.StartsWith("Dive Tele Out") || arena.StartsWith("Dive Pattern") || arena == "Dive End Beat" ||
                            arena.StartsWith("Retry Frame") || arena.StartsWith("Diving") ? Back.Wait : Back.CallIn,
        "Tele Out" or "Tele Out 2" or "Tele Out Type" => Back.Wait,
        _ => Back.Done
    };

    /// <summary>
    /// What an arena standing still at a takeover is told, if it is. It leaves Return by the word a dancer's own FSM gave
    /// it as the two met, and Wait For Dancer (the last one's dance) by that dancer's landing; copies run neither, so both
    /// dancers stood still until the next stun. A leading game passes Return within the frame, so none is seen there.
    /// </summary>
    public static string? GoesOn(string arena, string dancer) => arena switch {
        "Return" or "Dive Return" => "PTN 1",
        // the dancer's states that only the arena ends
        "Wait For Dancer" when dancer is "Idle" or "Aiming" or "Dash v2" or "Jump v2" or Combo or "Maintain Spin" or "Lift" or
            "Catch Look" or "Land Alone" or "Sing" => "DANCERS READY",
        _ => null
    };

    /// <summary>
    /// Whether an arena moving on at a takeover can still come to stand: the last one's dancer is in the air, or it is in
    /// a combo of its own, which ends in Return, where only a dancer that danced it lets it go on.
    /// </summary>
    public static bool MayStand(string arena) => arena == "Wait For Dancer" || arena.StartsWith("Combo");

    /// <summary>
    /// Where a wheel is in its turn at this clock. One a little off (a beat's delay, a hit's freeze in one game alone) is
    /// eased there by a fifth of its own speed; one further off, just come in or back on camera, is put there.
    /// </summary>
    public static float TurnedTo(float elapsed, float duration, float clock, float dt) {
        var off = Mod(clock - elapsed + duration / 2, duration) - duration / 2;
        return Mod(elapsed + (System.Math.Abs(off) > 0.5f ? off : System.Math.Max(-dt / 5, System.Math.Min(dt / 5, off))), duration);
    }

    private static float Mod(float value, float by) => (value % by + by) % by;
}
