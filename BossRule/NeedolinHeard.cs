using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7 sounds A, E1 and E6) Mr Mushroom and a small thread memory hear the other players' Needolin as their own game's
/// (<see cref="NeedolinHearing"/>). A game whose own hero plays the Needolin (HeroPerformanceRegion.IsPerforming) in a
/// room with one of them tells the room where it plays; the other games count that player, around that place, in
/// HeroPerformanceRegion's range checks for those objects, and count the other players' copies in the memory's own trigger
/// ranges. So each game brings him out of the ground and shows the memory's glow and words for whichever player plays.
/// </summary>
internal static class NeedolinHeard {
    private static IClientApi? _api;

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    // The other players' copies in this room this frame (for the memory's trigger ranges)
    private static readonly List<Vector2> Others = new();

    // Each other player who plays the Needolin here, by name: their region's centre and until when the word holds
    private static readonly Dictionary<string, (Vector2 Centre, float Until)> Playing = new();

    // This room's objects that hear the others (found by name, at most every FindEveryS while others are here)
    private static readonly HashSet<GameObject> Hearers = new();
    private static string? _scene;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    private static float _nextFind;
    private const float FindEveryS = 2f;

    private static bool _sentPlaying;
    private static float _lastSent = -999f;

    // HeroPerformanceRegion's own box (its serialized fields) and range test, read from the game's
    private static readonly AccessTools.FieldRef<HeroPerformanceRegion, Vector2> CentreOffset =
        AccessTools.FieldRefAccess<HeroPerformanceRegion, Vector2>("centreOffset");
    private static readonly AccessTools.FieldRef<HeroPerformanceRegion, Vector2> InnerSize =
        AccessTools.FieldRefAccess<HeroPerformanceRegion, Vector2>("innerSize");
    private static readonly AccessTools.FieldRef<HeroPerformanceRegion, Vector2> OuterSize =
        AccessTools.FieldRefAccess<HeroPerformanceRegion, Vector2>("outerSize");
    private static readonly System.Reflection.FieldInfo Instance =
        AccessTools.Field(typeof(HeroPerformanceRegion), "_instance");
    private static readonly Func<Vector2, Vector2, Vector2, bool> IsInRange =
        AccessTools.MethodDelegate<Func<Vector2, Vector2, Vector2, bool>>(
            AccessTools.Method(typeof(HeroPerformanceRegion), "IsInRange"));
    private static readonly AccessTools.FieldRef<CheckTrackTriggerCount, TrackTriggerObjects> Track =
        AccessTools.FieldRefAccess<CheckTrackTriggerCount, TrackTriggerObjects>("track");

    public static void Connect(IClientApi api) => _api = api;

    /// <summary>Every frame while connected: the other players here, this room's hearers, and this game's own word.</summary>
    public static void Tick() {
        Others.Clear();
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            Hearers.Clear();
            Playing.Clear();
            _nextFind = 0f;
        }

        if (_api == null || scene == null || !HearsOthers()) return;
        foreach (var other in _api.ClientManager.Players) {
            if (other.IsInLocalScene && other.PlayerContainer != null) Others.Add(other.PlayerContainer.transform.position);
        }

        if (Others.Count == 0) return;
        if (Time.unscaledTime >= _nextFind) {
            _nextFind = Time.unscaledTime + FindEveryS;
            Hearers.RemoveWhere(go => go == null);
            foreach (var name in NeedolinHearing.Names) {
                if (GameObject.Find(name) is { } go) Hearers.Add(go);
            }
        }

        var playing = Hearers.Count > 0 && HeroPerformanceRegion.IsPerforming;
        if (!NeedolinHearing.Sends(playing, _sentPlaying, Time.unscaledTime, _lastSent)) return;
        if (Instance.GetValue(null) is not HeroPerformanceRegion region || region == null) return;
        _sentPlaying = playing;
        _lastSent = Time.unscaledTime;
        var centre = (Vector2) region.transform.position + CentreOffset(region);
        Send?.Invoke(scene, NeedolinHearing.Format(_api.ClientManager.Username, playing, centre.x, centre.y));
    }

    /// <summary>Another game's word: its player plays the Needolin here (around that centre), or stopped.</summary>
    public static void Echo(string scene, string body) {
        if (scene != _scene || !HearsOthers() || NeedolinHearing.Parse(body) is not { } word) return;
        if (!word.Playing) {
            Playing.Remove(word.Player);
            return;
        }

        if (!Playing.ContainsKey(word.Player)) {
            Debug.Log($"[BossRule] {word.Player} plays the Needolin here: heard by {Hearers.Count} object(s) ({scene})");
        }

        Playing[word.Player] = (new Vector2(word.X, word.Y), Time.unscaledTime + NeedolinHearing.Holds);
    }

    /// <summary>HeroPerformanceRegion.GetAffectedState: a hearer also hears the others' Needolin.</summary>
    public static void AffectedPostfix(Transform transform, bool ignoreRange,
        ref HeroPerformanceRegion.AffectedState __result) {
        if (Playing.Count == 0 || transform == null || !Hearers.Contains(transform.gameObject)) return;
        __result = Stronger(__result, Heard(transform.position, ignoreRange, null));
    }

    /// <summary>HeroPerformanceRegion.GetAffectedStateWithRadius: the same, from the point of the radius nearest each player.</summary>
    public static void AffectedRadiusPostfix(Transform transform, float radius,
        ref HeroPerformanceRegion.AffectedState __result) {
        if (Playing.Count == 0 || transform == null || !Hearers.Contains(transform.gameObject)) return;
        __result = Stronger(__result, Heard(transform.position, false, radius));
    }

    /// <summary>CheckTrackTriggerCount.CheckCount: a hearer's trigger range (a memory's Fade Up Range, Needolin Range)
    /// counts the other players' copies inside it too.</summary>
    public static void CountPostfix(CheckTrackTriggerCount __instance, ref bool __result) {
        if (Others.Count == 0 || Hearers.Count == 0 || __instance.Fsm?.GameObject is not { } owner ||
            !Hearers.Contains(owner)) return;
        var track = Track(__instance);
        if (track == null || track.GetComponent<Collider2D>() is not { } area || area == null) return;
        var inside = 0;
        foreach (var other in Others) {
            if (area.OverlapPoint(other)) inside++;
        }

        if (inside == 0) return;
        __result = (track.InsideCount + inside).Test((global::Extensions.IntTest) (object) __instance.test.Value,
            __instance.count.Value);
    }

    /// <summary>The strongest state the playing others give a point: the game's own box around each one's centre.</summary>
    private static HeroPerformanceRegion.AffectedState Heard(Vector2 pos, bool ignoreRange, float? radius) {
        var heard = HeroPerformanceRegion.AffectedState.None;
        if (Instance.GetValue(null) is not HeroPerformanceRegion region || region == null) return heard;
        foreach (var playing in Playing.Values) {
            if (playing.Until < Time.unscaledTime) continue;
            var centre = playing.Centre;
            var at = radius is { } r ? HeroPerformanceRegion.GetPosInRadius(centre, pos, r) : pos;
            var state = ignoreRange || IsInRange(at, centre, InnerSize(region))
                ? HeroPerformanceRegion.AffectedState.ActiveInner
                : IsInRange(at, centre, OuterSize(region))
                    ? HeroPerformanceRegion.AffectedState.ActiveOuter
                    : HeroPerformanceRegion.AffectedState.None;
            heard = Stronger(heard, state);
        }

        return heard;
    }

    private static HeroPerformanceRegion.AffectedState Stronger(HeroPerformanceRegion.AffectedState own,
        HeroPerformanceRegion.AffectedState other) =>
        (HeroPerformanceRegion.AffectedState) NeedolinHearing.Stronger((int) own, (int) other);

    /// <summary>Whether the hearers hear the other players.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch (it then reads false)
    public static bool HearsOthers() => true;
}
