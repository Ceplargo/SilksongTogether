using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (0.7.1 world, NOTES 3209) What a barrel's flung lava rock breaks is the scene host's word. Each game flies its own rock
/// (BreakDraws: the same way within a unit), so at the edge of its blast Dock_04's pole broke in one game only, or another
/// pole did. Now the scene host's rock alone breaks props, and names each one it broke to the other games, which break
/// it too. Enemies' and followed throws' prop hits are SSMP's (PropHits); this rock is neither.
/// </summary>
internal static class RockBreaks {
    public const string Prefix = "Rock broke: ";

    /// <summary>Sends to the room's other players; who runs the room. Set by the client add-on.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? SceneHost, NotSceneHost;

    private static readonly HashSet<GameObject> Flung = [];

    /// <summary>The switch its twin turns off (a skipped bool method returns false): each game's rock breaks its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HostDecides() => true;

    /// <summary>A breakable flings this rock (BreakDraws.FlingPrefix).</summary>
    public static void Follow(GameObject rock) {
        Flung.RemoveWhere(gone => !gone);
        Flung.Add(rock);
    }

    /// <summary>Harmony prefix of Breakable.Hit: a flung rock's hit passes by where another game runs the room.</summary>
    public static bool HitPrefix(Breakable __instance, HitInstance damageInstance, ref IHitResponder.HitResponse __result,
        out Vector3? __state) {
        __state = null;
        if (Flung.Count == 0 || !damageInstance.Source || !Flung.Contains(damageInstance.Source.transform.root.gameObject) ||
            !HostDecides()) return true;
        if (NotSceneHost?.Invoke() == true) {
            __result = IHitResponder.Response.None;
            return false;
        }

        if (!__instance.IsBroken) __state = __instance.transform.position;
        return true;
    }

    /// <summary>Harmony postfix of Breakable.Hit: the scene host's rock broke it, so its name and place go out.</summary>
    public static void HitPostfix(Breakable __instance, Vector3? __state) {
        if (__state is not { } at || !__instance.IsBroken || SceneHost?.Invoke() != true ||
            GameManager.SilentInstance?.sceneName is not { } room) return;
        Send?.Invoke(room, Prefix + BrokenPropsRule.Write("rock", [(__instance.name, at.x, at.y)])[0]);
    }

    /// <summary>The scene host's rock broke a prop there: it breaks here too.</summary>
    public static void Received(string room, string text) {
        if (room != GameManager.SilentInstance?.sceneName || NotSceneHost?.Invoke() != true || !HostDecides() ||
            BrokenPropsRule.Read(text) is not { } told) return;
        var props = Object.FindObjectsByType<Breakable>(FindObjectsSortMode.None);  // a rock breaks a prop or two
        var places = Array.ConvertAll(props, p => (p.name, p.transform.position.x, p.transform.position.y));
        foreach (var sent in told.Broken) {
            var i = BrokenPropsRule.Pick(places, sent);
            if (i >= 0) props[i].BreakSelf();
            Debug.Log($"[BossRule] The scene host's rock broke {sent.Name} ({sent.X:0.0}, {sent.Y:0.0}): " +
                      (i >= 0 ? "broken here" : "no such prop here"));
        }
    }
}
