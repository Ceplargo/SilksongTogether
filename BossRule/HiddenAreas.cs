using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.21) The room's hidden areas, each uncovered here while another player's body is inside it
/// (<see cref="HiddenArea"/>): a Remasker through the game's own ForceUncovered, which nothing else in the game sets (its
/// own fade runs, and it saves the area as found, as the doer's game does); an Unmasker, which uncovers for good, through
/// its own Uncover (Bone_01's Secret Mask opened on the walker's screen only). A blackout mask's cover sprites are hidden
/// here while it is open for another player and this game's own hero is in no blackout mask (<see cref="HiddenArea.HidesCover"/>). (0.7.1) The glow over a
/// hidden spot (an "unmasker" FSM: Bonegrave's Col_Glow_Remasker, Under_27's twig wall) by its own two events, which it
/// hears from its own hero's touch only. A one-way wall's bells (Belltown_basement_03) rattle while any hero stands at
/// them: the wall's TrackTriggerResponder starts and stops the rattle for its own hero only.
/// </summary>
internal static class HiddenAreas {
    /// <summary>Adds the bodies of the other players in this room to the list; set by the client add-on.</summary>
    public static Action<List<GameObject>>? Friends;

    private static readonly AccessTools.FieldRef<Remasker, bool> BlackoutRef =
        AccessTools.FieldRefAccess<Remasker, bool>("blackoutMask");

    // the blackout masks this game's own hero is inside: the screen-wide dark is on while there is one
    private static readonly HashSet<UnityEngine.Object> InsideMasks =
        AccessTools.StaticFieldRefAccess<HashSet<UnityEngine.Object>>(typeof(MaskerBlackout), "_insideMasks");

    private static readonly AccessTools.FieldRef<Remasker, SpriteRenderer[]> SpritesRef =
        AccessTools.FieldRefAccess<Remasker, SpriteRenderer[]>("childSprites");

    // the blackout covers this hid: only these are shown again (a cover the game itself turned off stays off)
    private static readonly HashSet<SpriteRenderer> Hidden = [];

    private static string? _scene;
    // the masks the game has enabled, each with its own areas, told by their OnEnable and OnDisable (optimization, fix C:
    // a look for them every second took about 50 KB each time, test PC job 32b); an Unmasker has no OnDisable, so a
    // disabled one stays listed and is skipped, and the destroyed ones go at the next room
    private static readonly Dictionary<Remasker, Collider2D[]> Enabled = new();
    private static readonly Dictionary<Unmasker, Collider2D[]> EnabledUnmaskers = new();
    private static readonly Dictionary<PlayMakerFSM, Collider2D[]> Glows = new();
    private static readonly HashSet<PlayMakerFSM> Lit = [];  // the glows another player's body lit here
    private static bool _changed;
    private const string RattleWall = "One Way Wall";  // the only responders followed: what others set off is not known
    private static readonly Dictionary<TrackTriggerResponder, Collider2D[]> Rattles = new();
    private static readonly HashSet<TrackTriggerResponder> Held = [];  // rattling for another player's body
    private static readonly AccessTools.FieldRef<TrackTriggerResponder, TrackTriggerObjects> RattleTrigger =
        AccessTools.FieldRefAccess<TrackTriggerResponder, TrackTriggerObjects>("trigger");
    private static readonly AccessTools.FieldRef<TrackTriggerResponder, bool> Rattling =
        AccessTools.FieldRefAccess<TrackTriggerResponder, bool>("wasInside");
    private static readonly Action<TrackTriggerResponder, bool> Rattle =
        AccessTools.MethodDelegate<Action<TrackTriggerResponder, bool>>(
            AccessTools.Method(typeof(TrackTriggerResponder), "OnInsideStateChanged"));
    private static Remasker[] _masks = [];
    private static Unmasker[] _unmaskers = [];
    // the listed masks' copy that Tick walks (a mask enabled or disabled inside the walk changes only the list); and this frame's bodies (optimization, fix C: every frame built
    // them anew, 111 MB in 15 minutes of the host's game and 127 of the friend's, test PC job 28)
    private static Collider2D[][] _maskAreas = [], _unmaskerAreas = [];
    private static readonly List<GameObject> FriendObjects = [];
    private static readonly List<BoxCollider2D> Bodies = [];

    /// <summary>Every frame: each mask uncovered for whoever else is inside it; none while not connected.</summary>
    public static void Tick(bool connected) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene || _changed) Look(scene);

        Bodies.Clear();
        if (connected && Friends != null) {
            FriendObjects.Clear();
            Friends(FriendObjects);
            foreach (var go in FriendObjects) {
                var body = go ? go.GetComponent<BoxCollider2D>() : null;
                if (body && body!.enabled) Bodies.Add(body);
            }
        }

        for (var i = 0; i < _unmaskers.Length; i++) {
            var unmasker = _unmaskers[i];
            if (unmasker && unmasker.isActiveAndEnabled && HiddenArea.OpenFor(false, Inside(_unmaskerAreas[i]))) {
                unmasker.Uncover();  // once: it does nothing when already uncovered
            }
        }

        foreach (var (glow, areas) in Glows) {
            if (!glow || !glow.isActiveAndEnabled) continue;
            if (HiddenArea.OpenFor(false, Inside(areas))) {
                if (glow.ActiveStateName is not ("Idle" or "Fade In")) continue;  // the two that hear UNCOVER
                if (Lit.Add(glow)) Debug.Log($"[BossRule] Glow lit for another player: {glow.name} ({scene})");
                glow.SendEvent("UNCOVER");
            } else if (Lit.Remove(glow)) {
                glow.SendEvent("COVER");  // this game's own hero still inside lights it again in the next physics step
            }
        }

        foreach (var (wall, areas) in Rattles) {
            if (!wall || !wall.isActiveAndEnabled) continue;
            var friend = HiddenArea.OpenFor(false, Inside(areas));
            if (friend ? Held.Add(wall) : Held.Remove(wall)) {
                Debug.Log($"[BossRule] Wall bells {(friend ? "rattle" : "left")} for another player: {wall.transform.root.name} ({scene})");
            }
            var step = LampWords.Step(Rattling(wall), RattleTrigger(wall).IsInside, friend);
            if (step != LampStep.None) Rattle(wall, step == LampStep.Light);
        }

        for (var i = 0; i < _masks.Length; i++) {
            var mask = _masks[i];
            if (!mask) continue;
            var blackout = BlackoutRef(mask);
            var open = HiddenArea.OpenFor(blackout, Inside(_maskAreas[i]));
            if (mask.ForceUncovered != open) {
                Debug.Log($"[BossRule] Hidden area {(open ? "opened" : "left")} for another player: {mask.name} ({scene})");
                mask.ForceUncovered = open;
            }
            if (blackout) Show(mask, !HiddenArea.HidesCover(true, open, InsideMasks.Count > 0), scene);
        }
    }

    /// <summary>The game's masks tell this list when they are enabled and disabled.</summary>
    public static void Apply(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(Remasker), "OnEnable"),
            postfix: new HarmonyMethod(typeof(HiddenAreas), nameof(MaskEnabled)));
        harmony.Patch(AccessTools.Method(typeof(Remasker), "OnDisable"),
            postfix: new HarmonyMethod(typeof(HiddenAreas), nameof(MaskDisabled)));
        harmony.Patch(AccessTools.Method(typeof(Unmasker), "OnEnable"),
            postfix: new HarmonyMethod(typeof(HiddenAreas), nameof(UnmaskerEnabled)));
        harmony.Patch(AccessTools.Method(typeof(Trigger2dEvent), nameof(Trigger2dEvent.OnEnter)),
            postfix: new HarmonyMethod(typeof(HiddenAreas), nameof(GlowWaits)));
        harmony.Patch(AccessTools.Method(typeof(TrackTriggerResponder), "OnEnable"),
            postfix: new HarmonyMethod(typeof(HiddenAreas), nameof(RattleEnabled)));
        harmony.Patch(AccessTools.Method(typeof(TrackTriggerResponder), "OnInsideStateChanged"),
            prefix: new HarmonyMethod(typeof(HiddenAreas), nameof(RattlePrefix)));
    }

    private static void RattleEnabled(TrackTriggerResponder __instance) {
        if (Rattles.ContainsKey(__instance) || RattleTrigger(__instance) is not { } trigger || !trigger) return;
        for (var t = __instance.transform; t; t = t.parent) {
            if (!t.name.StartsWith(RattleWall)) continue;
            Rattles.Add(__instance, trigger.GetComponents<Collider2D>());
            return;
        }
    }

    // this game's own hero leaves while another player's body stays: the bells rattle on
    private static bool RattlePrefix(TrackTriggerResponder __instance, bool __0) => __0 || !Held.Contains(__instance);

    // a glow starts to wait for its hero's touch: listed (the masks' "unmasker" FSMs that open for good have no Fade In)
    private static void GlowWaits(Trigger2dEvent __instance) {
        if (__instance.Fsm is { Name: "unmasker", FsmComponent: { } fsm } && !Glows.ContainsKey(fsm) &&
            __instance.Fsm.GetState("Fade In") != null) {
            Glows.Add(fsm, fsm.GetComponents<Collider2D>());
        }
    }

    private static void MaskEnabled(Remasker __instance) {
        Enabled[__instance] = __instance.GetComponents<Collider2D>();
        _changed = true;
    }

    private static void MaskDisabled(Remasker __instance) => _changed = Enabled.Remove(__instance) | _changed;

    private static void UnmaskerEnabled(Unmasker __instance) {
        EnabledUnmaskers[__instance] = __instance.GetComponents<Collider2D>();
        _changed = true;
    }

    // the listed masks copied for Tick, after a room change or a mask enabled or disabled; its own method, so CoopQA
    // allocs reads its cost apart (job 32)
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void Look(string? scene) {
        if (scene != _scene) {
            Hidden.RemoveWhere(sprite => !sprite);
            foreach (var gone in EnabledUnmaskers.Keys.Where(unmasker => !unmasker).ToList()) EnabledUnmaskers.Remove(gone);
            foreach (var gone in Glows.Keys.Where(glow => !glow).ToList()) Glows.Remove(gone);
            Lit.RemoveWhere(glow => !glow);
            foreach (var gone in Rattles.Keys.Where(wall => !wall).ToList()) Rattles.Remove(gone);
            Held.RemoveWhere(wall => !wall);
        }
        _scene = scene;
        _changed = false;
        _masks = [.. Enabled.Keys];
        _maskAreas = [.. Enabled.Values];
        _unmaskers = [.. EnabledUnmaskers.Keys];
        _unmaskerAreas = [.. EnabledUnmaskers.Values];
    }

    // a blackout mask's cover sprites drawn or hidden; shown again only those this hid
    private static void Show(Remasker mask, bool shown, string? scene) {
        var changed = false;
        foreach (var sprite in SpritesRef(mask) ?? []) {
            if (!sprite) continue;
            if (!shown && sprite.enabled) {
                sprite.enabled = false;
                changed = Hidden.Add(sprite) | changed;
            } else if (shown && Hidden.Remove(sprite)) {
                sprite.enabled = true;
                changed = true;
            }
        }
        if (changed) Debug.Log($"[BossRule] Blackout cover {(shown ? "shown" : "hidden")} for another player: {mask.name} ({scene})");
    }

    // whether another player's body overlaps one of a mask's enabled areas
    internal static bool Inside(Collider2D[] areas) {
        if (Bodies.Count == 0) return false;
        foreach (var area in areas) {
            if (!area || !area.enabled) continue;
            foreach (var body in Bodies) {
                if (Physics2D.Distance(area, body).isOverlapped) return true;
            }
        }
        return false;
    }
}
