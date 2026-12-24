using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 World, NOTES 2808) This game's side of <see cref="HeartsOn"/>: while a player takes the Ward boss's or the Bell
/// Beast's Silk Heart, a player coming into its room does not load the boss again (the room part its loader adds while the
/// win is not saved). Lace stands in her room itself and is switched off there: her own FSM starts her fight and shuts
/// its gates. In Ward_02 and Lace's room that player's own heart comes out instead (LaceHeart).
/// </summary>
internal static class HeartRooms {
    private const string BossPart = "_boss";  // Ward_02_boss, Bone_05_boss
    private static HashSet<string> _on = new();

    private const string LaceRoom = "Song_Tower_01", Lace = "Lace Boss2 New";
    private const string WardRoom = "Ward_02", WardArena = "Boss Scene";

    /// <summary>The word that the Ward boss, not started, was taken away in the scene host's game (LaceHeart.Send).</summary>
    public const string BossGone = LaceHeart.Prefix + "boss gone";

    /// <summary>Whether this game runs its room; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private static string? _keptOut;
    private static float _nextLook;

    /// <summary>The server told the rooms whose heart a player is taking.</summary>
    public static void Told(string word) =>
        _on = new HashSet<string>(word.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The room whose boss this game just kept out, told once, or null. Asked every frame.</summary>
    public static string? TakeKeptOut() {
        KeepLaceOut();
        TakeWardAway();
        var room = _keptOut;
        _keptOut = null;
        return room;
    }

    /// <summary>Lace up in her room while a player takes her heart: she can only have come back with the room.</summary>
    private static void KeepLaceOut() {
        if (!_on.Contains(LaceRoom) || GameManager.SilentInstance?.sceneName != LaceRoom || Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 0.25f;
        if (!KeepsOut() || RoomScan.All<HealthManager>(false).FirstOrDefault(h => h.gameObject.name == Lace) is not { } lace) return;
        Debug.Log($"[BossRule] {Lace} switched off: another player is taking her Silk Heart");
        lace.gameObject.SetActive(false);
        _keptOut = LaceRoom;
    }

    /// <summary>(NOTES 2815) The player taking the heart was lost, so the Ward boss loaded again; now a player is back in
    /// the memory. Where he is run and nobody has started him, he goes, and the heart comes out.</summary>
    private static void TakeWardAway() {
        if (!_on.Contains(WardRoom) || GameManager.SilentInstance?.sceneName != WardRoom || Time.unscaledTime < _nextLook ||
            SceneHost?.Invoke() != true) return;
        _nextLook = Time.unscaledTime + 0.25f;
        if (KeepsOut() && SwitchWardOff()) LaceHeart.Send?.Invoke(WardRoom, BossGone);
    }

    /// <summary>The game that runs the room took him away: this game's own arena must not start without him.</summary>
    public static void WardGone() {
        if (GameManager.SilentInstance?.sceneName == WardRoom) SwitchWardOff();
    }

    /// <summary>Not inlined: a check's red skips it (he then stays, NOTES 2815).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SwitchWardOff() {
        var arena = RoomScan.All<PlayMakerFSM>(false).FirstOrDefault(f => f.gameObject.name == WardArena && f.FsmName == "Control");
        if (arena == null || !LaceHeartRule.BossGoes(arena.ActiveStateName, LaceHeart.IsOut)) return false;
        Debug.Log("[BossRule] the Ward boss, not started, switched off: a player is back in his Silk Heart's memory");
        arena.gameObject.SetActive(false);
        _keptOut = WardRoom;
        return true;
    }

    /// <summary>Harmony prefix on SceneAdditiveLoadConditional.TryTestLoad: whether a room part loads.</summary>
    public static bool TestPrefix(string ___sceneNameToLoad, ref bool __result) {
        var room = GameManager.SilentInstance?.sceneName;
        if (room == null || ___sceneNameToLoad != room + BossPart || !_on.Contains(room) || !KeepsOut()) return true;
        if (_keptOut != room) Debug.Log($"[BossRule] {___sceneNameToLoad} not loaded: another player is taking its Silk Heart");
        _keptOut = room;
        __result = false;
        return false;
    }

    /// <summary>Whether the boss is kept out. Not inlined: a check's red skips it (it then reads false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsOut() => true;
}
