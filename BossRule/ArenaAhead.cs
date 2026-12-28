using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3) While an ordinary arena waits for the other player (ArenaHold), each game shuts the gates ahead of its own
/// hero (no arena can be walked past without beating it): the held start shut none, so a player
/// could cross the arena within the wait and leave by its far side. The gate the hero came in by, and one right behind
/// it, stay open (WayIn, from the hero's walk through the room), so nobody is locked in alone. They open again as the
/// hero walks back out through its way in, or as the wait ends with no fight; the fight's own start shuts them all.
/// </summary>
internal static class ArenaAhead {
    private const float StepLength = 0.5f; // between two points of the walk
    private const int LongestWalk = 4000;

    private static readonly List<(float X, float Y)> Walk = new();
    private static readonly List<Door> Opening = new();
    private static string? _room; // the walk's
    private static BattleScene? _battle;
    private static List<Door> _shut = new();
    private static WayIn.Box? _way;
    private static bool _inFar; // the arena's side of the way in

    /// <summary>A gate the arena's start shuts: by its FSM's BG CLOSE, or a lever gate by its own Gate (ForceClose).</summary>
    internal sealed record Door(Transform At, PlayMakerFSM? Fsm, Gate? Lever);

    /// <summary>Not inlined: arena_ahead's twin switches it off with a patch, and the gates ahead stand open again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShutsAhead() => true;

    /// <summary>Once per frame, before ArenaHold's: the hero's walk; the shut gates open once the hero is out again.</summary>
    public static void Tick() {
        Opening.RemoveAll(d => !d.At || d.Fsm == null || d.Fsm.ActiveStateName.Contains("Open"));
        // some gates take no BG OPEN while they still close (Slab_23's, the black thread ones), so it is sent until taken
        foreach (var door in Opening) door.Fsm!.SendEvent("BG OPEN");
        if (HeroController.SilentInstance is not { } hero) return;
        // on its way into or out of a room, or in another one than the walk's (the hero stays "in position" through a door)
        if (!hero.isHeroInPosition || hero.transitionState != GlobalEnums.HeroTransitionState.WAITING_TO_TRANSITION ||
            GameManager.instance.sceneName != _room) {
            Walk.Clear();
            _room = GameManager.instance.sceneName;
            return;
        }

        var at = (hero.transform.position.x, hero.transform.position.y);
        if (Walk.Count == 0 || Vector2.Distance(new Vector2(at.x, at.y), new Vector2(Walk[^1].X, Walk[^1].Y)) >= StepLength) {
            if (Walk.Count == LongestWalk) Walk.RemoveRange(0, LongestWalk / 2);
            Walk.Add(at);
        }

        if (_battle is null) return;
        if (!_battle) Forget();
        else if (StartGate.BattleCompleted(_battle)) Open("it is won");
        else if (_way is { } way && Far(way, at) != _inFar) Open("the hero walked out again");
    }

    /// <summary>
    /// This game's hero stands in an arena that waits (area: what it walked into): every open gate but its way in shuts.
    /// </summary>
    public static void Shut(BattleScene battle, Collider2D area) {
        if (_battle == battle || !ShutsAhead() || HeroController.SilentInstance is not { } hero) return;
        var at = (hero.transform.position.x, hero.transform.position.y);
        var doors = Doors(battle);
        var boxes = doors.Select(d => BoxOf(d.At)).ToList();
        var middle = Presence.ArenaBounds(area).center;
        var (gate, open) = WayIn.Of(Walk.Append(at).ToList(), boxes, (middle.x, middle.y));
        if (gate >= 0 && Far(boxes[gate], at) != Far(boxes[gate], (middle.x, middle.y))) return; // still outside it (Slab_23)
        Forget();
        _battle = battle;
        _way = gate < 0 ? null : boxes[gate];
        _inFar = gate >= 0 && Far(boxes[gate], at);
        // one still opening from the last time it shut counts as ours, so it opens again after this one too
        _shut = doors.Where((d, i) => !open[i] && (!IsShut(d) || Opening.Any(o => o.At == d.At))).ToList();
        Opening.RemoveAll(o => _shut.Any(d => d.At == o.At));
        foreach (var door in _shut) {
            if (door.Lever != null) door.Lever.ForceClose();
            else door.Fsm!.SendEvent("BG CLOSE");
        }

        Debug.Log($"[BossRule] The arena {battle.name} waits: the way in stays open " +
                  $"({Names(doors.Where((_, i) => open[i]))}), shut ahead: {Names(_shut)}; the hero " +
                  $"at {at.x:F1}, {at.y:F1}, first at {Walk.DefaultIfEmpty(at).First()}");
    }

    /// <summary>The wait ended with no fight, or the hero is out: what was shut opens again.</summary>
    public static void Open(string why) {
        if (_battle is null) return;
        Debug.Log($"[BossRule] The gates ahead open again, {why}: {Names(_shut.Where(d => d.At))}");
        foreach (var door in _shut.Where(d => d.At)) {
            // not Gate.Open: it marks a lever gate opened for good, and the fight's end would not open it again
            if (door.Lever != null) door.Lever.OpenWithDelay(0f);
            else Opening.Add(door);
        }

        Forget();
    }

    public static List<Door> OpenDoors(BattleScene battle) => Doors(battle).Where(d => d.Fsm != null && !IsShut(d)).ToList();

    /// <summary>Those of these gates that shut since: the hero stands outside, and ArenaGates shuts them as it walks in.</summary>
    public static void OpenAgain(List<Door> doors) => Opening.AddRange(doors.Where(d => d.At && IsShut(d)));

    /// <summary>Postfix on <c>BattleScene.LockInBattle</c>: the fight shut every gate itself, and its end opens them.</summary>
    public static void LockPostfix(BattleScene __instance, bool __runOriginal) {
        if (!__runOriginal) return;
        Opening.RemoveAll(d => !d.At || d.At.IsChildOf(__instance.transform));
        if (_battle == __instance) Forget();
    }

    private static void Forget() {
        _battle = null;
        _shut = new List<Door>();
        _way = null;
    }

    private static List<Door> Doors(BattleScene battle) {
        var doors = battle.gates == null ? new List<Door>() : battle.gates.transform.Cast<Transform>()
            .Select(t => new Door(t, t.GetComponent<PlayMakerFSM>(), t.GetComponent<Gate>()))
            .Where(d => d.Fsm != null && Closes(d.Fsm)).ToList();
        // a lever gate the start's own event closes (Room_CrowCourt's)
        doors.AddRange(battle.GetComponentsInChildren<Gate>()
            .Where(g => doors.All(d => d.At != g.transform) && !string.IsNullOrEmpty(battle.battleStartEventRegister) &&
                        g.GetComponents<EventRegister>().Any(e => e.SubscribedEvent == battle.battleStartEventRegister))
            .Select(g => new Door(g.transform, null, g)));
        return doors.Where(d => d.At.gameObject.activeInHierarchy).ToList();
    }

    private static bool Closes(PlayMakerFSM fsm) =>
        fsm.FsmGlobalTransitions.Concat(fsm.FsmStates.SelectMany(s => s.Transitions)).Any(t => t.EventName == "BG CLOSE");

    /// <summary>Shut or shutting already: "Closed", "Close 2", "Quick Close"; a lever gate by its own word.</summary>
    private static bool IsShut(Door door) {
        if (door.Lever == null) return door.Fsm!.ActiveStateName.Contains("Clos");
        var gate = Traverse.Create(door.Lever);
        return gate.Field<bool>("isClosed").Value ||
               !gate.Field<bool>("activated").Value && gate.Field("startState").GetValue().ToString() != "StartOpen";
    }

    /// <summary>A gate's box, on or off: of its solid colliders, of all when it has none (Under_07's vents).</summary>
    private static WayIn.Box BoxOf(Transform gate) {
        var all = gate.GetComponentsInChildren<Collider2D>(true);
        var parts = all.Any(c => !c.isTrigger) ? all.Where(c => !c.isTrigger).ToArray() : all;
        var bounds = parts.Length > 0 ? Presence.ArenaBounds(parts[0]) : new Bounds(gate.position, new Vector3(1f, 7f));
        foreach (var part in parts) bounds.Encapsulate(Presence.ArenaBounds(part));
        return new WayIn.Box(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
    }

    private static bool Far(WayIn.Box gate, (float X, float Y) at) => (gate.Tall ? at.X : at.Y) >= gate.Along;

    private static string Names(IEnumerable<Door> doors) => string.Join(", ", doors.Select(d => d.At.name).DefaultIfEmpty("none"));
}
