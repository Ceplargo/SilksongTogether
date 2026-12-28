using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed stage object that waits a random time before it acts waits for the scene host's word
/// instead. The Ant Trapper's ground spikes (Spike Traps: Trapper Boss Spike, (1), (2), FSM Control) wait 0.35 to 0.65 s
/// in Trap Pause, and a copy got there three ways: given the host's state in Idle, or in Init at lag, or by her copy's own
/// TRAP when that came after the spike was switched on (2026-12-17_133218-pair2). Its own wait ran, and one that was the
/// shorter showed its dust, rose and shook up to 0.17 s before the host's (29 of 150 rises of 2026-12-17's rematch rows, 8
/// by more than 0.1 s; its hurting box follows the host's parts and was not early). Put back to Idle, which does nothing
/// but listen, it rises as it is given the host's Antic. Trobbio's fireworks blow so too (Timer). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class OwnPauses {
    /// <summary>The pause a copy does not run. Compared before its name is read (a Unity name is a new string).</summary>
    public const string Pause = "Trap Pause";

    /// <summary>(coop, 0.7.3) A floor of Grand Mother Silk's waits 0 to 0.3 s in it before its warning (SilkSpikes).</summary>
    private const string FloorDelay = "Attack Delay";

    /// <summary>Whether a state is one of the pauses. Compared before the object's name is read.</summary>
    public static bool IsPause(string? state) => state is Pause or "Pause" or "Pause 2" or FloorDelay;

    /// <summary>(coop, 0.7.3) The state a copy is given for the host's <paramref name="state"/>: its own pause may be over
    /// within the one frame before <see cref="Waits"/> is asked, so it is given Idle at once (one of Silk's floors rose 0.13 s early).</summary>
    public static string Gives(string state, string name, string fsm) =>
        IsPause(state) ? Waits(state, name, fsm) ?? state : state;

    /// <summary>The state a copy that entered its own pause waits in, or null.</summary>
    /// <remarks>(coop, 0.7.3) The Blue Whale's vines (Lifeblood Vines Parent) wait 0.01 to 0.5 s in Pause or Pause 2,
    /// then grow and hurt.</remarks>
    public static string? Waits(string? state, string name, string fsm) =>
        fsm == "Control" && name.StartsWith(state == Pause ? "Trapper Boss Spike" : state == FloorDelay ? "Spike Floor " : "Lifeblood Vines Parent", StringComparison.Ordinal) &&
        IsPause(state) && Follows() ? "Idle" : null;

    /// <summary>The state whose wait a firework's copy does not run out. Compared before its name is read.</summary>
    public const string Antic = "Antic";

    /// <summary>
    /// (coop, 0.7.1 looks) How far a stage copy's wait may have run while the host's still waits: Trobbio's fireworks
    /// (Flare Glitter 1 to 5, FSM Control) warn 1.15 s in Antic, then blow, and each game ran that out itself. The slow
    /// motion of his death stretched an 18 ms gap to a blast 0.48 s early in the friend's game, and one blown more than
    /// 60 ms before the host's word came rang a second explosion with it (2026-12-20_050701-sweep, _050242-sweep-pair2).
    /// The copy keeps GivenTimers.ArmsAfter to run, so it blows by the host's word, and by itself once none comes.
    /// </summary>
    public static float Timer(string? state, string name, string fsm, string? host, float timer, float time) =>
        (WaitsToFire(state, name, fsm, host) || WaitsToRise(state, name, fsm, host)) && timer > time - GivenTimers.ArmsAfter ||
        // (coop, 0.7.3) a dead pirate's loose cannon or ball blows where and when the host's does (FollowedCorpses)
        state == Antic && host is Antic or "Idle" && fsm == "Control" && FollowedCorpses.IsPiece(name) &&
        timer > time - GivenTimers.ArmsAfter ||
        // (coop, 0.7.3) a cannon's ball in flight (CannonballBursts.Flight)
        state == CannonballBursts.Flight && host == CannonballBursts.Flight && fsm == CannonballBursts.Fsm &&
        timer > time - GivenTimers.ArmsAfter && CannonballBursts.IsBall(name) && CannonballBursts.WaitsForWord() ||
        state == Antic && host is Antic or "Init" && timer > time - GivenTimers.ArmsAfter && fsm == "Control" &&
        (name.StartsWith("Flare Glitter ", StringComparison.Ordinal) && WaitsToBlow() ||
         GivenTimers.IsBoxBomb(name) && BombsWaitToBlow())
            ? System.Math.Max(0f, time - GivenTimers.ArmsAfter) : timer;

    /// <summary>The state in which a summoned fireball waits to shoot. Compared before its name is read.</summary>
    public const string FollowHero = "Follow Hero";

    /// <summary>
    /// (coop, 0.7.1 sounds B) Whether a Wisp Fireball's copy (the Father of the Flame's, a Farmer Wisp's) waits for the
    /// host's to go for its shot. Each game drew the 0.75 to 1.2 s wait itself: a copy with the shorter one shot up to
    /// 0.4 s early, then was given the host's shot too, so the other player heard two (2026-12-21_163924-sweep-pair4).
    /// </summary>
    private static bool WaitsToFire(string? state, string name, string fsm, string? host) =>
        state == FollowHero && host is "Fly Start" or FollowHero or "Request Attack" && fsm == "Control" &&
        name.StartsWith("Wisp Fireball(", StringComparison.Ordinal) && FireballsWaitToFire();

    /// <summary>The state in which a thrown lilypad or a kelp Hulk's bomb waits to rise. Compared before its name is read.</summary>
    public const string Init = "Init";

    /// <summary>
    /// (coop, 0.7.1 sounds B) Whether a copy of Palestag's lilypad waits for the host's to rise. He throws up to four at
    /// once; each waits a random 0 to 0.25 s, and the game leaves out a rise or burst too close to the last. Each game drew
    /// its own waits, so other ones were left out on each screen (2026-12-22_021416-sweep-pair4, _021748-sweep-pair4).
    /// (coop, 0.7.3) The kelp Hulk's bombs too: each waits a random 0.1 to 1.1 s, then forms, warns and blows. 10 of 31
    /// formed early in the friend's game, by up to 0.77 s (2026-12-26_053051-sweep).
    /// </summary>
    private static bool WaitsToRise(string? state, string name, string fsm, string? host) =>
        state == Init && host is Init or "Pause" && fsm == "Control" &&
        (name.StartsWith("Cloverstag White Sickle(", StringComparison.Ordinal) ||
         name.StartsWith("Bay Kelp Jelly Bomb(", StringComparison.Ordinal)) && LilypadsWaitToRise();

    /// <summary>The switch the twin skips: a copy's lilypad or kelp bomb rises after its own wait, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LilypadsWaitToRise() => true;

    /// <summary>The switch the twin skips: a copy's fireball shoots after its own wait, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FireballsWaitToFire() => true;

    /// <summary>The switch the twin skips: the copy's own warning runs out, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsToBlow() => true;

    /// <summary>The switch bomb_arming+blast's twin skips. His bombs the same: 0.3 s of their 0.75 s warning was gone at
    /// once when the friend's game hung as the host's word of it came (2026-12-20, probe_bomb_stall).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool BombsWaitToBlow() => true;

    /// <summary>The switch the twin skips: the copy's own pause runs, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
