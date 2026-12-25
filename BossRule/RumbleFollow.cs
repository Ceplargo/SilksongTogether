using System;
using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TeamCherry.SharedUtils;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.2, NOTES 3484) The world's random rumbles start together on every screen in a room: a room's own (Coral_11's dust
/// storms) and the camera's, which shakes whole map zones. Each game drew its own waits (20 to 60 s), rumble, sound and
/// length (WorldRumbleManager.DoRumbles). Now the game that runs the room draws and tells the room; the others start the
/// same one when told and draw none. Only that loop is shared: a rumble a script sets off (ForceRumble, DoRumbleNow) plays
/// where its script runs, as before. A game that prevents rumbles just then, or whose manager was put away, stays without.
/// Alone in a room, or not connected, a game draws as the game alone does.
/// </summary>
internal static class RumbleFollow {
    public const string Prefix = "Rumble:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Connected, and another game runs this room.</summary>
    public static Func<bool>? NotSceneHost;

    /// <summary>The manager whose own loop runs right now; null outside it (a script's rumble, a told one).</summary>
    private static WorldRumbleManager? _looping;

    /// <summary>Harmony postfix on WorldRumbleManager.DoRumbles: the same loop, known as such while it runs.</summary>
    public static void LoopPostfix(WorldRumbleManager __instance, ref IEnumerator __result) => __result = Loop(__instance, __result);

    private static IEnumerator Loop(WorldRumbleManager manager, IEnumerator game) {
        while (true) {
            _looping = manager;
            try {
                if (!game.MoveNext()) yield break;
            } finally {
                _looping = null;
            }

            yield return game.Current;
        }
    }

    /// <summary>Harmony prefix on WorldRumbleManager.DoNewRumble: the loop's next one is drawn here, or not yet.</summary>
    public static bool DrawPrefix(WorldRumbleManager __instance, ref float __result) {
        if (_looping != __instance || RumbleWords.Hold(Follows(), Time.timeAsDouble, __instance.WaitEndTime) is not { } wait) return true;
        __result = wait;
        return false;
    }

    /// <summary>Whether another game draws this room's rumbles.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // rumbles_together's twin skips it
    private static bool Follows() => NotSceneHost?.Invoke() == true;

    /// <summary>Harmony postfix on WorldRumbleManager.DoNewRumble: what this game's loop drew, to the room's others.</summary>
    public static void DrawPostfix(WorldRumbleManager __instance, bool __runOriginal, float __result) {
        if (!__runOriginal || _looping != __instance || GameManager.SilentInstance?.sceneName is not { } room) return;
        var m = Traverse.Create(__instance);
        var rumble = m.Field("currentRumble").GetValue();
        if (rumble == null) return;
        var group = m.Field("sceneRumbleGroup").GetValue();
        var clip = m.Property("ActiveSoundSource").Field("audioSource").GetValue<AudioSource>().clip;
        var draw = new RumbleDraw(PathOf(__instance.transform),
            Array.IndexOf(m.Field("rumbleGroups").GetValue<Array>(), group),
            Array.IndexOf(Traverse.Create(group).Field("Rumbles").GetValue<Array>(), rumble),
            clip == null ? -1 : Array.IndexOf(Traverse.Create(rumble).Field("Sounds").GetValue<AudioClip[]>(), clip),
            (float) (__instance.SoundEndTime - Time.timeAsDouble), __result);
        Send?.Invoke(room, Prefix + RumbleWords.Word(draw));
    }

    /// <summary>The scene host's game drew a rumble: this game starts the same one.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Echo(string word) {
        if (!Follows() || RumbleWords.Parse(word) is not { } draw) return;
        var manager = UnityEngine.Object.FindObjectsByType<WorldRumbleManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(x => PathOf(x.transform) == draw.Path);
        if (manager == null) return;
        var m = Traverse.Create(manager);
        var group = m.Field("sceneRumbleGroup").GetValue();
        // no loop: put away by a script, or no rumbles in this room for this game
        if (group == null || m.Field("rumbleRoutine").GetValue() == null || m.Property("IsRumblesPrevented").GetValue<bool>() ||
            Array.IndexOf(m.Field("rumbleGroups").GetValue<Array>(), group) != draw.Group) return;
        var rumbles = Traverse.Create(group).Field("Rumbles");
        var all = rumbles.GetValue<Array>();
        if (draw.Which < 0 || draw.Which >= all.Length) return;
        var rumble = Traverse.Create(all.GetValue(draw.Which));
        var (sounds, length) = (rumble.Field("Sounds"), rumble.Field("length"));
        var (allSounds, ownLength) = (sounds.GetValue<AudioClip[]>(), length.GetValue());
        // the game's own start, with one rumble, one sound and one length to draw from
        try {
            var one = Array.CreateInstance(all.GetType().GetElementType()!, 1);
            one.SetValue(all.GetValue(draw.Which), 0);
            rumbles.SetValue(one);
            if (draw.Sound >= 0 && draw.Sound < allSounds.Length) sounds.SetValue(new[] { allSounds[draw.Sound] });
            length.SetValue(new MinMaxFloat(draw.Length, draw.Length));
            manager.ForceRumble();
        } finally {
            rumbles.SetValue(all);
            sounds.SetValue(allSounds);
            length.SetValue(ownLength);
        }

        // this game's next is due when the scene host's is, should it run the room by then
        m.Property("WaitEndTime").SetValue(Time.timeAsDouble + draw.Wait);
        Debug.Log($"[BossRule] Rumble by the room: {word}");
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
