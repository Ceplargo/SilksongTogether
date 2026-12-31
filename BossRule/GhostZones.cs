using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends, NOTES 4255) The hero of a player dead for good touches nothing, so no zone of the
/// room knew them: the music of the room before, no light round them, the camera too low in a boss fight. The eight kinds
/// that are only sight and sound are told that the hero is in them while the watched friend stands there, through the
/// zone's own handler. Nothing else in the room hears of it. No search: one physics question a frame, at the friend's place.
/// </summary>
internal static class GhostZones {
    private static readonly Action<TrackTriggerObjects, Collider2D> TrackIn = Of<TrackTriggerObjects>("OnTriggerEnter2D"),
        TrackOut = Of<TrackTriggerObjects>("OnTriggerExit2D");
    private static readonly Action<CameraOffsetArea, Collider2D> OffsetIn = Of<CameraOffsetArea>("OnTriggerEnter2D"),
        OffsetOut = Of<CameraOffsetArea>("OnTriggerExit2D");
    private static readonly Action<Remasker, Collider2D> MaskIn = Of<Remasker>("OnTriggerEnter2D"),
        MaskOut = Of<Remasker>("OnTriggerExit2D");
    private static readonly Action<SceneAppearanceRegion, Collider2D> LookOut = Of<SceneAppearanceRegion>("OnTriggerExit2D");
    private static readonly Action<SceneAppearanceRegion, Collider2D, bool> LookIn =
        AccessTools.MethodDelegate<Action<SceneAppearanceRegion, Collider2D, bool>>(
            AccessTools.Method(typeof(SceneAppearanceRegion), "HandleTriggerEnter"));
    private static readonly Action<AreaTitleController, Collider2D> TitleIn = Of<AreaTitleController>("OnTriggerEnter2D");

    private static readonly AccessTools.FieldRef<SceneAppearanceRegion, HashSet<GameObject>> LookHolds =
        AccessTools.FieldRefAccess<SceneAppearanceRegion, HashSet<GameObject>>("insideObjs");
    private static readonly AccessTools.FieldRef<CameraTarget, List<CameraOffsetArea>> Offsets =
        AccessTools.FieldRefAccess<CameraTarget, List<CameraOffsetArea>>("cameraOffsetAreas");
    private static readonly AccessTools.FieldRef<Remasker, bool> MaskHolds =
        AccessTools.FieldRefAccess<Remasker, bool>("isInside");
    private static readonly AccessTools.FieldRef<AreaTitleController, bool> TitlePlayed =
        AccessTools.FieldRefAccess<AreaTitleController, bool>("played"), TitleEntered =
        AccessTools.FieldRefAccess<AreaTitleController, bool>("triggerEntered");

    // A room's colour markers (GradeMarker) look at the hero every second frame, and the game draws a mix only when it
    // changed since it last drew one, in any room: a hero who comes in beside a marker is drawn as the room comes up, a
    // ghost, who stands there a moment later, was not (Bone Bottom by right2: the room's green)
    private const int PaintFrames = 3;
    private static readonly ZoneSteps<Component> Steps = new();
    private static readonly HashSet<Component> Now = new(), None = new();
    private static readonly List<Collider2D> Touched = new();
    private static readonly Dictionary<Collider2D, Component[]> Known = new();  // this room's, each looked at once
    private static BoxCollider2D? _hero;
    private static bool _on;
    private static bool _first = true;
    private static int _paint;  // frames until the room's colours are drawn again

    /// <summary>Whether a ghost's zones go by its friend's place. Not inlined: a twin switches it off (then false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Asks() => true;

    /// <summary>Every frame. Nobody a ghost here: nothing is asked and no zone is touched.</summary>
    public static void Tick() {
        if (!Ghosts.Here || !Asks()) {
            if (_on) LeaveAll();
            return;
        }

        if (HeroController.SilentInstance is not { isHeroInPosition: true } hero || hero.cState.isTriggerEventsPaused ||
            !CameraLockArea.IsInApplicableGameState() || Ghosts.WatchedObject is not { activeInHierarchy: true } friend) return;
        // the camera looks ahead to the side its own hero faces
        var right = friend.transform.lossyScale.x < 0f;
        if (right != hero.cState.facingRight) {
            if (right) hero.FaceRight();
            else hero.FaceLeft();
        }

        if (_hero == null) _hero = hero.GetComponent<BoxCollider2D>();
        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(hero.gameObject.layer));
        Physics2D.OverlapBox((Vector2) friend.transform.position + _hero.offset, _hero.size, 0f, filter, Touched);
        Now.Clear();
        foreach (var at in Touched) {
            if (!Known.TryGetValue(at, out var zones)) {
                Known[at] = zones = at.isTrigger ? at.GetComponents<Component>().Where(IsZone).ToArray() : [];
            }
            foreach (var zone in zones) Now.Add(zone);
        }

        _on = true;
        Steps.Look(Now, Holds, Enter, Leave);
        if (_first) _paint = PaintFrames;
        _first = false;
        if (_paint > 0 && --_paint == 0) GameCameras.instance.sceneColorManager.UpdateScript(forceUpdate: true);
    }

    /// <summary>The active scene changed: the old room's zones are gone, and the camera's offsets would stay with it.</summary>
    public static void SceneChanged() {
        if (_on) LeaveAll();
        Known.Clear();
        _first = true;
    }

    private static void LeaveAll() {
        _on = false;
        if (_hero != null) Steps.Look(None, Holds, Enter, Leave);
    }

    private static bool IsZone(Component c) => c is CameraLockArea or CameraOffsetArea or MusicRegion or AtmosRegion
        or DarknessRegion or SceneAppearanceRegion or Remasker or AreaTitleController;

    private static bool Holds(Component zone) => zone switch {
        TrackTriggerObjects z => z.insideObjectsList.Contains(_hero!.gameObject),
        SceneAppearanceRegion z => LookHolds(z).Contains(_hero!.gameObject),
        CameraOffsetArea z => Offsets(GameCameras.instance.cameraTarget).Contains(z),
        Remasker z => MaskHolds(z),
        AreaTitleController z => TitlePlayed(z) || TitleEntered(z),
        _ => true
    };

    private static void Enter(Component zone) {
        switch (zone) {
            case TrackTriggerObjects z: TrackIn(z, _hero!); break;
            case SceneAppearanceRegion z: LookIn(z, _hero!, _first); break;  // as the room comes up: at once, no fade
            case CameraOffsetArea z: OffsetIn(z, _hero!); break;
            case Remasker z: MaskIn(z, _hero!); break;
            case AreaTitleController z: TitleIn(z, _hero!); break;
        }
    }

    private static void Leave(Component zone) {
        if (zone is CameraOffsetArea offset) OffsetOut(offset, _hero!);  // also one that went with its room
        if (!zone) return;
        switch (zone) {
            case TrackTriggerObjects z: TrackOut(z, _hero!); break;
            case SceneAppearanceRegion z: LookOut(z, _hero!); break;
            case Remasker z: MaskOut(z, _hero!); break;
        }
    }

    private static Action<T, Collider2D> Of<T>(string handler) =>
        AccessTools.MethodDelegate<Action<T, Collider2D>>(AccessTools.Method(typeof(T), handler));
}
