using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// A player the server knows of, whether they are still connected, and whether they stand where the fight starts.
/// </summary>
internal record PlayerPresence(ushort Id, string Name, bool Connected, bool InArea);

/// <summary>
/// Whether a boss fight may start, who is missing (in alphabetical order) and how many of the connected players are in.
/// </summary>
internal record WaitResult(bool Allowed, IReadOnlyList<string> Missing, int Present, int Total);

/// <summary>
/// The waiting rule: a listed boss fight starts only when every connected player is in its area. Unity-free.
/// </summary>
internal static class WaitRule {
    public static WaitResult Evaluate(IReadOnlyCollection<PlayerPresence> players) {
        var connected = players.Where(p => p.Connected).ToList();
        var missing = connected.Where(p => !p.InArea).Select(p => p.Name)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        return new WaitResult(missing.Count == 0, missing, connected.Count - missing.Count, connected.Count);
    }

    /// <summary>
    /// (0.7.3) Whether the hold moves to this start FSM: the held one is off (<paramref name="heldOn"/>) and this one, on a
    /// part of SSMP's copy of the boss, is on. The Pirate Captain's talk sits on him, so in a game that does not run him the
    /// player walks up to his copy: alone at his feet it talked, and saved it, with the other elsewhere in the room. Not for
    /// a copied body itself (<paramref name="name"/>), whose FSM the scene host's words drive. Not inlined:
    /// probe_captain+alone skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsCopys(bool heldOn, bool on, string name) =>
        !heldOn && on && !name.EndsWith("(Clone)", StringComparison.Ordinal);

    /// <summary>
    /// (0.7.4, NOTES 4430) Whether the Pirate Captain's opening talk stays shut: his shrine's crest is had. He lies in the
    /// room until the last player has closed its message, and a player back before them who stepped to his feet began his
    /// fight again, over the other's message.
    /// </summary>
    public static bool StaysBeaten(string owner, string start, bool crest) =>
        crest && start == "CATCH" && owner == "Final Intro NPC";

    /// <summary>
    /// With the wait rule off, whether this game holds a start that went off with its own player outside the arena: the
    /// friend's, whose start range hears the scene host's player walk in; (0.7.3) the scene host's too while nobody is in
    /// it. The last fighter walked out, the game of the player at the door took the room over with a start still held, and
    /// the boss began a fight with nobody.
    /// </summary>
    public static bool StaysOpen(bool sceneHost, WaitResult players, bool localIn) =>
        !localIn && (!sceneHost || players.Present == 0);

    /// <summary>
    /// (coop) An ordinary wave arena's wait (ArenaHold): only the heroes in its room count, so a player elsewhere in the
    /// world does not hold the start (the room's runner is then the one inside anyway). The project's ruling,
    /// 2026-11-20: Room_CrowCourt's arena started alone in a game that does not run the room and shut its hero in.
    /// </summary>
    public static WaitResult EvaluateRoom(IEnumerable<(PlayerPresence Player, bool InRoom)> players) =>
        Evaluate(players.Where(p => p.InRoom).Select(p => p.Player).ToList());

    /// <summary>
    /// (coop) How long an ordinary arena's start waits for the heroes in its room before it starts for all anyway (2026-11-20). One number for every such wait: World A's Lava Challenge door uses it too.
    /// </summary>
    public const float RoomWaitS = 5f;

    /// <summary>An ordinary arena's held start goes once everyone in the room is in, or RoomWaitS after it was held.</summary>
    public static bool RoomMayStart(WaitResult result, float heldS) => result.Allowed || heldS >= RoomWaitS;

    /// <summary>The chat line while an ordinary arena waits: <c>Waiting for Bob, 4 s</c> (whole seconds left, at least 1).</summary>
    public static string RoomMessage(WaitResult result, float heldS) =>
        $"Waiting for {string.Join(", ", result.Missing)}, {Math.Max(1, (int)Math.Ceiling(RoomWaitS - heldS))} s";

    /// <summary>
    /// The chat line while the fight waits: <c>Waiting for Bob, Carol (1 of 3 in the arena)</c>.
    /// </summary>
    public static string Message(WaitResult result, string place = "in the arena") =>
        $"Waiting for {string.Join(", ", result.Missing)} ({result.Present} of {result.Total} {place})";

    /// <summary>(0.7.1 hits, K10) The chat line while a fight waits for a game still loading its boss.</summary>
    public static string LoadMessage(IReadOnlyList<string> names) =>
        $"Waiting for {string.Join(" and ", names.Select(n => n + "'s"))} game{(names.Count > 1 ? "s" : "")} to load";

    /// <summary>
    /// (coop, 0.5 enemies B) Whether a fight's held start that just went here is told to the scene host: in a game that
    /// is not the scene host and did not only follow the scene host's start. Grand Mother Silk's challenge pressed by
    /// the player whose game does not run her started her there (silk_intro's follow), but the scene host's StartGate
    /// never started: she kept her base health and the server never heard the fight start.
    /// </summary>
    public static bool TellsSceneHost(bool sceneHost, bool followed) => !sceneHost && !followed;
}
