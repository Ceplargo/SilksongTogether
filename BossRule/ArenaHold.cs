using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using SSMP.Api.Client;
using UnityEngine;
using Trigger2dEvent = HutongGames.PlayMaker.Actions.Trigger2dEvent;

namespace BossRule;

/// <summary>
/// (coop) An ordinary wave arena (a BattleScene in a room the boss catalog does not list) waits to start until every hero
/// in its room is inside it, as a boss room's start does (StartGate): each game starts its own arena as its own hero
/// walks into the arena's collider, and only the scene host's start reaches the others (ArenaWaves) and only its win
/// ends theirs (ArenaWins). So a hero whose game does not run the room, walking in alone, started its arena there alone:
/// its gates shut, the room's runner never started its own, nobody could win it, and that hero stayed shut in until the
/// other walked in too (Room_CrowCourt's lever row, probe_cc_lever, b-cc-before-hostff-p4.log, 2026-11-20). The held
/// start leaves the hero's way in open, so the first hero in can walk out again while it waits, and shuts the gates ahead
/// of it (0.7.3, ArenaAhead); the boss wait line shows. Only heroes in
/// the arena's room count (WaitRule.EvaluateRoom). 2026-11-20: the wait lasts WaitRule.RoomWaitS at most, then the fight
/// starts for all (ArenaStarts) and a hero still outside keeps its gates open until it walks in (ArenaGates).
/// Only a start by a hero walking into the arena's own collider is held (BattleScene.OnTriggerEnter2D): an arena its
/// FSM starts from elsewhere (Ant_21's, its resting guard woken by a hit) has no walk-in to wait for, and held it never
/// started (b-hold-arenas2-p4.log: Ant_21's Battle Scene Init held in every case); the scene host's start that a
/// following game copies (ArenaWaves) is no walk-in either.
/// (0.7.1 hits, S31) The Heavy Sentry's arena (Hang_04) starts by its Start Range, whose FSM plays the intro first: that
/// walk-in is held the same way (RangePrefix), so the intro waits too and plays once, as the wait ends.
/// </summary>
internal static class ArenaHold {
    /// <summary>SSMP's client manager; set by the client add-on.</summary>
    public static IClientManager? Client;

    /// <summary>Sends the waiting line for a scene to the server ("" once nobody is missing); set by the client add-on.</summary>
    public static Action<string, string>? SendStatus;

    private static BattleScene? _held;
    private static Fsm? _range; // the Start Range whose walk-in is held, null when the arena's own is
    private static float _heldAt;
    private static string _scene = "";
    private static string _message = "";
    private static bool _letting;
    private static bool _walkingIn;

    /// <summary>Prefix on <c>BattleScene.OnTriggerEnter2D</c>: a start made inside it is a hero walking in.</summary>
    public static void TriggerPrefix() => _walkingIn = true;

    /// <summary>Finalizer on <c>BattleScene.OnTriggerEnter2D</c>: the walk-in is over, however it ended.</summary>
    public static void TriggerFinalizer() => _walkingIn = false;

    /// <summary>
    /// Whether ordinary arenas wait for everyone in the room. Not inlined: arena_alone's twin switches it off with a
    /// patch, and the hero walking in alone is shut in again.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsArenas() => true;

    /// <summary>
    /// Prefix on <c>BattleScene.StartBattle</c>, before the others (ArenaWaves' wave send checks that it ran): hold an
    /// ordinary arena's start while a hero in its room stands outside it.
    /// </summary>
    public static bool StartBattlePrefix(BattleScene __instance) {
        return _letting || !_walkingIn || MayStart(__instance, null);
    }

    /// <summary>Whether a walk-in starts the arena now; else it is held (range: its Start Range's FSM, or null).</summary>
    private static bool MayStart(BattleScene __instance, Fsm? range) {
        if (!HoldsArenas() || !InSession() || Client is not { } client) return true;
        var scene = ArenaStart.RoomOf(__instance.gameObject.scene.name, GameManager.SilentInstance?.sceneName);
        if (ArenaWins.CatalogRoom?.Invoke(scene) != false || StartGate.BattleStarted(__instance) ||
            StartGate.BattleCompleted(__instance)) {
            return true;
        }

        if (Evaluate(Area(__instance, range), client).Allowed) {
            if (_held == __instance) Clear();
            return true;
        }

        if (_held != __instance) {
            Clear();
            _held = __instance;
            _range = range;
            _heldAt = Time.unscaledTime;
            _scene = scene;
            Debug.Log($"[BossRule] Holding the arena {__instance.name} in {scene} until everyone in the room is inside");
        }

        return false;
    }

    /// <summary>Prefix on <c>Trigger2dEvent.DoTriggerEnter2D</c>: hold a hero's walk into an arena's Start Range
    /// (ArenaStart.IsRangeWalkIn) while a hero in its room stands outside that range; one into a won arena's starter
    /// (ArenaStart.IsStarterWalkIn) is spent. Patched there, where the walk-in
    /// comes from, so it runs only as something enters such a trigger, not on every event of every FSM.</summary>
    public static bool RangePrefix(Trigger2dEvent __instance) {
        if (__instance.Fsm is not { Owner: PlayMakerFSM owner } fsm ||
            !ArenaStart.IsStarterWalkIn(owner.gameObject.name, fsm.ActiveStateName, __instance.sendEvent?.Name) ||
            owner.GetComponentInParent<BattleScene>() is not { } battle) {
            return true;
        }

        if (SpendsWonRanges() && ArenaStart.RangeSpent(InSession(), StartGate.BattleCompleted(battle))) {
            // spent as the scene host's range is after its own walk-in: its Roar Lock set Activated, the FSM bool its
            // PersistentBoolItem saves (left false, the room's saved Start Range read True and False across the games:
            // the world sweep's Hang_04 friend late, 2026-12-21_003054-world-pair2)
            if (fsm.Variables.FindFsmBool("Activated") is { } activated) activated.Value = true;
            Debug.Log($"[BossRule] The arena {battle.name}'s {owner.gameObject.name}, walked into after its win: spent, nothing " +
                      $"starts ({Time.unscaledTime:F3})");
            return false;
        }

        return !ArenaStart.IsRangeWalkIn(owner.gameObject.name, fsm.ActiveStateName, __instance.sendEvent?.Name) || MayStart(battle, fsm);
    }

    /// <summary>
    /// Whether a won arena's Start Range walk-in is spent (ArenaStart.RangeSpent). Not inlined: a twin switches it off
    /// with a patch, and the late friend's gates shut again on the won arena (the world sweep's Hang_04 "friend late").
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SpendsWonRanges() => true;

    /// <summary>Once per frame: tell the room who is missing when that changes, and let the held start go once nobody is.</summary>
    public static void Tick() {
        if (_held == null) return;
        if (!_held || !_held.isActiveAndEnabled || StartGate.BattleStarted(_held) || StartGate.BattleCompleted(_held) ||
            _range != null && _range.ActiveStateName != "Idle" || !InSession() || Client is not { } client) {
            // no fight: what the wait shut ahead opens again (ArenaAhead); one that starts shuts them itself
            if (_held && !StartGate.BattleStarted(_held) && (_range == null || _range.ActiveStateName == "Idle")) {
                ArenaAhead.Open("the wait ended with no fight");
            }

            Clear();
            return;
        }

        var area = Area(_held, _range);
        var result = Evaluate(area, client);
        var heldS = Time.unscaledTime - _heldAt;
        var go = WaitRule.RoomMayStart(result, heldS);
        var message = go || !LocalInside(area) ? "" : WaitRule.RoomMessage(result, heldS);
        if (message != _message) {
            _message = message;
            SendStatus?.Invoke(_scene, message);
        }

        if (!go) {
            if (ArenaGates.HeroInside(area)) ArenaAhead.Shut(_held, area[0]);
            return;
        }

        var battle = _held;
        var range = _range;
        Debug.Log(result.Allowed
            ? $"[BossRule] Everyone in {_scene} is inside the arena {battle.name}: it starts after {heldS:F1} s"
            : $"[BossRule] The arena {battle.name} in {_scene} waited {WaitRule.RoomWaitS:F0} s: it starts for all " +
              $"({string.Join(", ", result.Missing)} still outside)");
        // a range can shut the gates itself, seconds before the fight (Bay_Ship_06's crew): not on a hero outside
        var open = range != null && !ArenaGates.HeroInside(area) ? ArenaAhead.OpenDoors(battle) : null;
        Clear();
        _letting = true;
        try {
            if (range != null) range.Event(FsmEvent.GetFsmEvent("ENTER"));
            else battle.StartBattle();
        } finally {
            _letting = false;
        }

        if (open != null) ArenaAhead.OpenAgain(open);
    }

    /// <summary>In a session (ArenaWins' scene host tests are true only then): the game alone holds nothing.</summary>
    private static bool InSession() => ArenaWins.SceneHost?.Invoke() == true || ArenaWins.NotSceneHost?.Invoke() == true;

    private static void Clear() {
        if (_message != "") SendStatus?.Invoke(_scene, "");
        _message = "";
        _held = null;
        _range = null;
    }

    private static Collider2D[] Area(BattleScene battle, Fsm? range) =>
        (range != null ? range.GameObject : battle.gameObject).GetComponents<Collider2D>();

    private static WaitResult Evaluate(Collider2D[] area, IClientManager client) {
        bool Inside(Vector3 p) => area.Length == 0 || area.Any(c => c != null && Contains(Presence.ArenaReach(c), p));

        var hero = HeroController.instance;
        var players = new List<(PlayerPresence, bool)> {
            (new PlayerPresence(Presence.LocalId, client.Username, true, hero != null && Inside(hero.transform.position)), true)
        };
        players.AddRange(client.Players.Select(p => (new PlayerPresence(p.Id, p.Username, true,
            p.IsInLocalScene && p.PlayerObject != null && Inside(p.PlayerObject.transform.position)), p.IsInLocalScene)));
        return WaitRule.EvaluateRoom(players);
    }

    private static bool LocalInside(Collider2D[] area) =>
        HeroController.instance is { } hero && area
            .Any(c => c != null && Contains(Presence.ArenaBounds(c), hero.transform.position));

    private static bool Contains(Bounds b, Vector3 p) =>
        p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;
}
