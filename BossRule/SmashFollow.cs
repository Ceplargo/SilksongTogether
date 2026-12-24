using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7 looks) A breakable tile (SmashableTile: the Last Judge room's gate posts) breaks as the scene host's game breaks
/// it. Each game rolled its own break at each Tile Smasher touch, with its own broken sprite and tilt, so a post broke
/// in one game only and its rocks showed there alone (SmashRule). In a game that follows the scene host a body's touch
/// does nothing; the scene host's breaks come with their sprite and tilt and break the post the same way here, rocks
/// included. Its own hero's touches still break posts in each game, as before.
/// (0.7.1) A tile also draws its broken sprite and tilt again whenever its saved break loads: on each later visit of the
/// Last Judge's arena, and in the room as the other game's saved break comes. Each game drew at random; now a tile there
/// draws by its own path (SmashRule.Seed), once.
/// </summary>
internal static class SmashFollow {
    public const string Prefix = "Smash: ";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game is in a session and not the scene host; set by the client add-on.</summary>
    public static Func<bool>? NotSceneHost;

    private static bool _echoing;

    private static readonly AccessTools.FieldRef<SmashableTile, bool> IsSmashed =
        AccessTools.FieldRefAccess<SmashableTile, bool>("isSmashed");
    private static readonly AccessTools.FieldRef<SmashableTile, SpriteRenderer> Renderer =
        AccessTools.FieldRefAccess<SmashableTile, SpriteRenderer>("sprite");
    private static readonly AccessTools.FieldRef<SmashableTile, Sprite[]> Smashed =
        AccessTools.FieldRefAccess<SmashableTile, Sprite[]>("smashedSprites");
    private static readonly AccessTools.FieldRef<SmashableTile, GameObject> OnSmash =
        AccessTools.FieldRefAccess<SmashableTile, GameObject>("activateOnSmash");

    /// <summary>The switch its twin turns off (a skipped bool method returns false): each game rolls its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsSmashes() => true;

    private static bool Follows() => FollowsSmashes() && NotSceneHost?.Invoke() == true;

    /// <summary>Harmony prefix of SmashableTile.OnTriggerEnter2D: a follower passes a body's touch by.</summary>
    public static bool EnterPrefix(SmashableTile __instance, Collider2D collision, out bool __state) {
        __state = IsSmashed(__instance);
        return !SmashRule.Skips(Follows(), _echoing, collision && collision.GetComponentInParent<HeroController>() != null);
    }

    /// <summary>The switch its twin turns off (a skipped bool method returns false): each game draws at random.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsAlike() => true;

    /// <summary>Harmony prefix of SmashableTile.SetSmashed: a tile drawn broken stays as it is (the game adds its tilt each
    /// time), and one still whole draws by its path.</summary>
    public static bool DrawPrefix(SmashableTile __instance, out UnityEngine.Random.State? __state) {
        __state = null;
        if (!DrawsAlike() || __instance.gameObject.scene.name != "Coral_Judge_Arena") return true;
        var renderer = Renderer(__instance);
        if (renderer && renderer.sprite && Array.IndexOf(Smashed(__instance) ?? [], renderer.sprite) >= 0) {
            IsSmashed(__instance) = true;
            return false;
        }

        __state = UnityEngine.Random.state;
        UnityEngine.Random.InitState(SmashRule.Seed(PathOf(__instance.transform)));
        return true;
    }

    /// <summary>Harmony postfix of SmashableTile.SetSmashed: the game's own random numbers go on as they were.</summary>
    public static void DrawPostfix(UnityEngine.Random.State? __state) {
        if (__state is { } state) UnityEngine.Random.state = state;
    }

    /// <summary>Harmony postfix of SmashableTile.OnTriggerEnter2D: the scene host's break goes to the room.</summary>
    public static void EnterPostfix(SmashableTile __instance, bool __state) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene == null || _echoing || !SmashRule.Sends(Follows(), __state, IsSmashed(__instance))) return;
        var renderer = Renderer(__instance);
        var sprite = renderer ? Array.IndexOf(Smashed(__instance) ?? [], renderer.sprite) : -1;
        var path = PathOf(__instance.transform);
        Debug.Log($"[BossRule] Smash sent: {path} (sprite {sprite})");
        Send?.Invoke(scene, Prefix + SmashRule.Text(path, sprite, __instance.transform.localEulerAngles.z));
    }

    /// <summary>The scene host's game broke a post: this game's breaks too, with its sprite, tilt and rocks.</summary>
    public static void Echo(string text) {
        if (!Follows() || SmashRule.Parse(text) is not { } sent) return;
        var (path, sprite, angle) = sent;
        var tile = Find(path);
        if (tile == null || IsSmashed(tile)) return;
        _echoing = true;
        try {
            IsSmashed(tile) = true;
            var renderer = Renderer(tile);
            if (renderer) {
                renderer.enabled = true;
                var sprites = Smashed(tile) ?? [];
                if (sprite >= 0 && sprite < sprites.Length) renderer.sprite = sprites[sprite];
                var euler = tile.transform.localEulerAngles;
                euler.z = angle;
                tile.transform.localEulerAngles = euler;
            }

            if (OnSmash(tile) is { } rocks && rocks) rocks.SetActive(true);
            Debug.Log($"[BossRule] Smash applied: {path} (sprite {sprite})");
        } finally {
            _echoing = false;
        }
    }

    private static SmashableTile? Find(string path) {
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded || s.name == "DontDestroyOnLoad") continue;
            foreach (var root in s.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<SmashableTile>(true))
                if (PathOf(t.transform) == path) return t;
        }

        return null;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
