using UnityEngine;

namespace BossRule;

/// <summary>(0.7.3) The Blue Angel's grab in the running game: what <see cref="AngelGrab"/> says, done to her room's FSMs.</summary>
internal static class AngelGrabEnd {
    private const string Room = "Bay_Cave_10";

    public static System.Func<bool>? SceneHost;

    private static float _nextLook;
    private static bool _alone;

    /// <summary>The grab's scene while it has this hero.</summary>
    public static PlayMakerFSM? Holding() =>
        GameManager.SilentInstance?.sceneName != Room ? null
        : RoomScan.All<PlayMakerFSM>().Find(f => f.FsmName == "Control" && AngelGrab.Holds(f.gameObject.name, f.ActiveStateName));

    /// <summary>Puts the hero back in the arena with its picture, light and camera, and tells her the hold is over.</summary>
    public static void Release(PlayMakerFSM scene, HeroController hero) {
        scene.SetState(AngelGrab.Release);
        // her catch's glow, which the step after the catch switches off
        if (scene.FsmVariables.FindFsmGameObject("Angel_lense_grab_catch")?.Value is { } glow && glow) glow.SetActive(false);
        hero.SetHeroDeathPrefabOverride(null);  // the stage's white death, set by the kill
    }

    /// <summary>Prefix on EventRegister.SendEvent(int, GameObject).</summary>
    public static bool CatchPrefix(int eventNameHash) => !AngelGrab.Refuses(eventNameHash, Spectate.Watching);

    /// <summary>In the game that runs her: a hold whose player left ends, after two looks in a row a second apart.</summary>
    public static void Tick() {
        if (Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 1f;
        if (GameManager.SilentInstance?.sceneName != Room || SceneHost?.Invoke() != true) return;
        var controls = RoomScan.All<PlayMakerFSM>().FindAll(f => f.enabled && f.FsmName == "Control");
        var boss = controls.Find(f => f.gameObject.name == AngelGrab.Boss);
        var scene = controls.Find(f => f.gameObject.name == AngelGrab.Scene);
        var alone = boss && scene && AngelGrab.WaitsForNobody(boss!.ActiveStateName, scene!.ActiveStateName);
        if (alone && _alone) {
            boss!.SendEvent(AngelGrab.Ended);
            Debug.Log("[BossRule] The Blue Angel held a player who is gone: she fights on");
        }

        _alone = alone && !_alone;
    }
}
