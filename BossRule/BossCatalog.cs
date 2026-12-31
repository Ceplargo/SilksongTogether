using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BossRule;

/// <summary>
/// How a boss fight starts: an FSM that waits in <c>State</c> until <c>Event</c> (kind "fsm"), or a BattleScene
/// (kind "battleScene"). <c>From</c> (0.7.4): what a player uses to make it, whichever game runs the boss (OffStart).
/// </summary>
internal record BossStart(string Kind, string? Object, string? Fsm, string? State, string? Event, string? Then = null,
    string? From = null) {
    /// <summary>
    /// (0.7.2) The event its room makes by itself after that start event (<c>Then</c>), which the FSM hears only once past
    /// the first: the Ant Trapper's trap bench sends BENCH BREAK and drops its player through her Start Range (ENTER).
    /// Null for a refight's event.
    /// </summary>
    public string? ThenAfter(string sent) => Has(Event, sent) ? Then : null;

    /// <summary>
    /// Whether this fight's FSM, in <paramref name="state"/>, starts on <paramref name="fsmEvent"/>: each is one of the
    /// '|'-separated parts of <c>State</c> and <c>Event</c>.
    /// </summary>
    public bool StartsOn(string state, string fsmEvent) => Has(State, state) && Has(Event, fsmEvent);

    /// <summary>Whether that event is this start, whatever state its FSM is in.</summary>
    public bool Hears(string fsmEvent) => Has(Event, fsmEvent);

    /// <summary>Whether its FSM waits for this start in that state (one of <c>State</c>'s parts).</summary>
    public bool WaitsIn(string state) => Has(State, state);

    /// <summary>The first of its events: what a game that follows the scene host's start sends (StartGate.FollowStart).</summary>
    public string? FirstEvent => (Event ?? "").Split('|')[0] is { Length: > 0 } first ? first : null;

    /// <summary>
    /// Whether a '|'-separated list holds the item as one of its parts, without allocating: StartGate.ArmOnStart asks
    /// for every FSM event until a gate is armed in a boss room.
    /// </summary>
    private static bool Has(string? list, string item) {
        list ??= "";
        for (var at = 0;; at++) {
            var end = list.IndexOf('|', at);
            if (end < 0) end = list.Length;
            if (end - at == item.Length && string.CompareOrdinal(list, at, item, 0, item.Length) == 0) return true;
            if (end == list.Length) return false;
            at = end;
        }
    }
}

/// <summary>
/// Where players count as in the arena: inside a trigger object's collider (kind "trigger"), or anywhere in the room
/// (kind "room"). (0.7.2) Kind "box": inside a box of the room, its left, bottom, right and top, a hero's half past the
/// room's gates: a boss whose start had no trigger to name counted the whole room, so its start went at once and shut a
/// friend out at the door.
/// </summary>
internal record BossArea(string Kind, string? Object, IReadOnlyList<float>? Box = null) {
    /// <summary>Whether that place is inside the box; false for the other kinds.</summary>
    public bool BoxHolds(float x, float y) =>
        Box is { Count: 4 } b && x >= b[0] && y >= b[1] && x <= b[2] && y <= b[3];

    /// <summary>
    /// Whether a gate's close waits for this game's hero (BossGates): in a box room, while the hero is outside the box.
    /// </summary>
    public bool GateWaits(string fsmEvent, float x, float y) =>
        Kind == "box" && fsmEvent is "BG CLOSE" or "BG QUICK CLOSE" && !BoxHolds(x, y);
}

/// <summary>
/// A number the boss compares with its health to change phase, with its value at the boss's base health: an FSM
/// variable (<c>Var</c>), or a fixed number in an action, the first of type <c>Action</c> in <c>State</c>, its field
/// <c>Field</c> (Fourth Chorus's HP Check states compare with 451, 326 and 201 written in the action).
/// <c>Threaded</c> (0.7.2): in an Act 3 save the boss's FSM reads it after the game multiplied a void-taken boss's health,
/// so it follows that multiplier (the Savage Beastfly's 880 for 440); without it, it does not (the Vampire Gnat's 389).
/// </summary>
internal record BossPhase(string Object, string Fsm, string? Var, float Value, string? State = null, string? Action = null,
    string? Field = null, bool Threaded = false) {
    /// <summary>(0.7.4) The action's field, and which of its values for one of many: a method call's "parameters[1]".</summary>
    public (string Name, int? At) Slot() =>
        Field?.Split('[') is [var name, var at] ? (name, int.Parse(at.TrimEnd(']'))) : (Field ?? "", null);
}

/// <summary>
/// For an arena whose intro runs in the scene host's game only: once the scene host's start FSM is in <c>State</c>,
/// another game's start FSM still in one of <c>From</c> goes there too. <c>Echo</c>: states of the scene host's intro whose
/// actions the other games run on their own arena as the scene host's enters each (the Last Judge's gate pilgrims sing
/// from her arena's NPCs Start Singing, which in their games never comes).
/// </summary>
internal record BossFollow(string State, string From, IReadOnlyList<string> Echo) {
    /// <summary>
    /// The echo state to send as the scene host's arena moves from left to entered: an entry "A" when it enters A, an
    /// entry "A>B" when it goes from A to B, so A's own flow ran through it (the Last Judge's NPCs Start Singing cancels
    /// at once while her bells are not all rung, and then the host's pilgrims stay silent); else none.
    /// </summary>
    public string? EchoOn(string? left, string entered) =>
        Echo.Select(e => e.Split('>'))
            .FirstOrDefault(parts => parts.Length == 1 ? parts[0] == entered : parts[0] == left && parts[1] == entered)?[0];

    /// <summary>Whether a state is one of the echo states (an entry's part before any '>').</summary>
    public bool Echoes(string state) => Echo.Any(e => e.Split('>')[0] == state);
}

/// <summary>
/// One boss of the catalog (bosses.json): the PlayerData flag set when it is beaten, its room, how its fight starts,
/// its arena, the flags a fresh game needs for it to appear, its base health (what its room gives each body at load;
/// <c>BodyHp</c> for a body with its own) and its phase thresholds; <c>Onward</c>: what of its room its own start shuts and
/// a held fight shuts too, each with the doors it is onward from (StartGate.ShutsOnward); <c>Release</c>: its start leaves
/// the hero held until the boss's own FSM gives it back, so a game that does not run it gives its hero back once the fight
/// is on (StartGate.Release); <c>Refights</c>: (0.5 enemies B) other states of its start FSM from which its fight starts,
/// each with its event, on the start's FSM: a fight after a death to the boss comes there by its saved encounter (the Ant
/// Trapper's Idle waits for her Start Range's ENTER, not for her first fight's bench break), and BossRule held none of
/// them, so the retry started at once, with the other players not in and at one player's health (NOTES 744).
/// </summary>
internal record BossEntry(
    string Flag,
    string Scene,
    string Gate,
    string Boss,
    BossStart Start,
    BossArea Area,
    IReadOnlyDictionary<string, bool> Needs,
    int Hp,
    IReadOnlyList<BossPhase> Phases,
    IReadOnlyDictionary<string, int>? BodyHp = null,
    BossFollow? Follow = null,
    IReadOnlyList<BossOnward>? Onward = null,
    BossEnd? End = null,
    bool Release = false,
    IReadOnlyList<BossStart>? Refights = null,
    BossBeaten? Beaten = null,
    bool OrdinaryArenas = false
) {
    /// <summary>
    /// A body's base health, which the boss's health settings multiply.
    /// </summary>
    public int BaseHp(string body) => BodyHp != null && BodyHp.TryGetValue(body, out var hp) ? hp : Hp;

    /// <summary>
    /// Whether BossRule holds this event in that state of the start FSM: the catalog's start, or with refights on one of
    /// the refights, each with its own event in its own state only. Allocates nothing: StartGate.ArmOnStart asks it for
    /// every FSM event until a gate is armed in a boss room.
    /// </summary>
    public bool Holds(string state, string fsmEvent, bool refights) {
        if (Start.StartsOn(state, fsmEvent)) return true;
        if (!refights || Refights == null) return false;
        for (var i = 0; i < Refights.Count; i++) {
            if (Refights[i].StartsOn(state, fsmEvent)) return true;
        }

        return false;
    }

    /// <summary>
    /// The start whose FSM waits in that state (the catalog's, or with refights on a refight), or null: a game that
    /// follows the scene host's start sends its FSM that start's event (StartGate.FollowStart).
    /// </summary>
    public BossStart? WaitingIn(string state, bool refights) =>
        Start.WaitsIn(state) ? Start : refights ? Refights?.FirstOrDefault(r => r.WaitsIn(state)) : null;
}

/// <summary>
/// (coop, 0.5.1) How a row whose win sets no PlayerData bool is won (its key is no PlayerData field): Quest, a quest
/// accepted (the Summoned Saviour's "Steel Sentinel Pt2", which begins at his talk after the fight); Saved, a scene's
/// saved bool true, "scene/id" (the Moss Mother pair's Weave_03 "Boss Scene", their BattleScene's own); Battle, a
/// BattleScene whose end the win report (Spectate) takes as the win too (the Saviour's quest comes only with his talk);
/// State (0.7.3), "object|fsm|state", an FSM whose state the win report takes as the win (the Blue Whale's death saves
/// nothing: her arena's Control stands in End).
/// </summary>
internal record BossBeaten(string? Quest, string? Saved, string? Battle, string? State = null);

/// <summary>
/// (coop) What of a room its fight's start shuts that a held fight shuts too (its path's end), and the doors from which
/// it is the way onward (StartGate.ShutsOnward).
/// </summary>
internal record BossOnward(string Object, IReadOnlyList<string> From);

/// <summary>
/// (coop) A room that ends on its own FSM's state, not a wave arena's (the Widow's Boss Scene): the FSM (its path), the
/// state the room ends in, and the states before it from which a game that did not run the end follows there on the win
/// (RoomEnd).
/// </summary>
internal record BossEnd(string Object, string Fsm, string State, IReadOnlyList<string> From);

/// <summary>
/// Reads the boss catalog. Unity-free.
/// </summary>
internal static class BossCatalog {
    /// <exception cref="FormatException">An entry misses a value BossRule needs.</exception>
    public static IReadOnlyList<BossEntry> Load(string json) => JArray.Parse(json).Select(Entry).ToList();

    /// <summary>
    /// The entries a fight in this room could be for, best first: flag still false and every need met; more needs first
    /// (a variant with conditions of its own, such as a black-threaded one, before the plain fight), then catalog order.
    /// </summary>
    public static IReadOnlyList<BossEntry> Candidates(IEnumerable<BossEntry> entries, string scene, Func<string, bool> playerData,
        Func<BossBeaten, bool>? beaten = null) =>
        entries.Where(e => e.Scene == scene && !Won(e, playerData, beaten) && e.Needs.All(n => playerData(n.Key) == n.Value))
            .OrderByDescending(e => e.Needs.Count).ToList();

    /// <summary>(coop, 0.5.1) Whether a row is won: its flag true, or, for a row whose win sets no PlayerData bool, its
    /// "beaten" test (beaten: the game's read of it; null reads the flag).
    /// (0.7.3) A row with both is won by either: the Pirate Captain kneels before the talk that saves his flag. A key of our
    /// own ("coop...") is no flag.</summary>
    public static bool Won(BossEntry e, Func<string, bool> playerData, Func<BossBeaten, bool>? beaten = null) =>
        e.Beaten is { } b && beaten != null
            ? beaten(b) || !e.Flag.StartsWith("coop", StringComparison.Ordinal) && playerData(e.Flag)
            : playerData(e.Flag);

    /// <summary>
    /// (0.7.1 looks) Whether a fight is won by its arena's end: the arena saves the boss's flag itself (its
    /// setPDBoolOnEnd: the Crow Court, the Roachkeeper Chef, the Broodmother, the Raging Conchfly, the Swamp Shaman) and
    /// has ended (completed). The save comes 1 s plus the arena's end pause later (the court: 13.5 s), and only the
    /// report of the win starts the friend's end, which then plays in full: its gates opened 26.5 s after the win, 13 s
    /// after the host's (NOTES 2971, 3101). Spectate reports the win at the arena's end.
    /// </summary>
    public static bool WonByArena(string flag, string? arenaSaves, bool completed) => completed && arenaSaves == flag;

    /// <summary>
    /// (0.7.1 looks) Whether a boss flag already saved still waits to be reported won: its room's arena also saves it
    /// and has not ended yet (arenaOpen), for at most ArenaWaitS. The Swamp Shaman saves her flag as she dies (her Death
    /// Hit), 5.8 s before her arena ends; the win reported then started the friend's end early, and its gates opened
    /// 6.7 s before the host's (2026-12-21_013253-pair2, NOTES 3104). The cap: an arena that never ends holds no fight.
    /// </summary>
    public static bool WinWaitsForArena(bool arenaOpen, float sinceFlagS) => arenaOpen && sinceFlagS < ArenaWaitS;

    public const float ArenaWaitS = 15f;

    /// <summary>
    /// (0.7.3) The flag whose save ends a boss room's battle in the games that don't run the room, null where the boss's
    /// defeat does: a fight that starts as a battle and counts as won by its boss's state, before the game saves it. The
    /// town's Pirate Captain counts as beaten as he kneels, so that a player who is down comes back for his farewell, and
    /// the farewell's last step ends the battle: the other player's camera was let go about 2 s after he knelt (NOTES 3935).
    /// </summary>
    public static string? EndsWhenSaved(IEnumerable<BossEntry> bosses, string scene) =>
        bosses.FirstOrDefault(e => e.Scene == scene && e.Start.Kind == "battleScene" && e.Beaten?.State != null &&
                                   !e.Flag.StartsWith("coop", StringComparison.Ordinal))?.Flag;

    private static BossEntry Entry(JToken e) {
        var flag = (string?) e["flag"] ?? "?";
        JToken Need(string key) => e[key] ?? throw new FormatException($"{flag}: missing {key}");

        var start = Need("start");
        var area = Need("area");
        return new BossEntry(
            flag,
            (string) Need("scene")!,
            (string) Need("gate")!,
            (string) Need("boss")!,
            new BossStart((string) start["kind"]!, (string?) start["object"], (string?) start["fsm"],
                (string?) start["state"], (string?) start["event"], (string?) start["then"], (string?) start["from"]),
            new BossArea((string) area["kind"]!, (string?) area["object"],
                (area["box"] as JArray)?.Select(n => (float) n).ToArray()),
            (e["needs"] as JObject)?.Properties().ToDictionary(p => p.Name, p => (bool) p.Value)
            ?? new Dictionary<string, bool>(),
            (int) Need("hp"),
            (e["phases"] as JArray)?.Select(p =>
                new BossPhase((string) p["object"]!, (string) p["fsm"]!, (string?) p["var"], (float) p["value"]!,
                    (string?) p["state"], (string?) p["action"], (string?) p["field"], (bool?) p["threaded"] ?? false)
            ).ToList() ?? new List<BossPhase>(),
            (e["bodyHp"] as JObject)?.Properties().ToDictionary(p => p.Name, p => (int) p.Value),
            e["follow"] is JObject follow
                ? new BossFollow((string) follow["state"]!, (string) follow["from"]!,
                    ((string?) follow["echo"])?.Split('|') ?? [])
                : null,
            (e["onward"] as JArray)?.Select(o => new BossOnward((string) o["object"]!,
                (o["from"] as JArray)?.Select(d => (string) d!).ToList() ?? new List<string>())).ToList()
            ?? new List<BossOnward>(),
            e["end"] is JObject end
                ? new BossEnd((string) end["object"]!, (string) end["fsm"]!, (string) end["state"]!,
                    ((string) end["from"]!).Split('|'))
                : null,
            (bool?) e["release"] ?? false,
            // a refight runs on the start's own FSM: only its state and event are its own
            (e["refights"] as JArray)?.Select(r => new BossStart((string) start["kind"]!, (string?) start["object"],
                (string?) start["fsm"], (string?) r["state"], (string?) r["event"])).ToList() ?? new List<BossStart>(),
            e["beaten"] is JObject beaten
                ? new BossBeaten((string?) beaten["quest"], (string?) beaten["saved"], (string?) beaten["battle"],
                    (string?) beaten["state"])
                : null,
            (bool?) e["ordinaryArenas"] ?? false
        );
    }

    /// <summary>
    /// Whether the arena rules treat scene as a boss room (ArenaWins.CatalogRoom): its wave arenas start, shut and end
    /// by the fight's own rules (StartGate), not as ordinary arenas. (0.6 world B, 6a) A boss whose room's wave arenas
    /// are not its fight says ordinaryArenas, and while the switch is on they follow as any room's: Memory_Coral_Tower's
    /// four chambers before the Coral King started and ended in one game only, so the friend was shut in (NOTES 1023).
    /// </summary>
    public static bool ArenaRoom(IEnumerable<BossEntry> bosses, string scene, bool ordinaryArenas) =>
        bosses.Any(e => e.Scene == scene && !(ordinaryArenas && e.OrdinaryArenas));
}
