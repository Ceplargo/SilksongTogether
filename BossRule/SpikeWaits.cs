using System.Runtime.CompilerServices;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 sounds B, NOTES 3226) Crust King Khann's roar spikes come up at the same moment in every game. The same holder's
/// spikes rise in each (StepFollows), but each spike then waited a roll of its own game's (WaitRandom, 1 to 1.2 s), so its
/// hit box came on and went off up to 0.24 s apart. Each spike's wait is now drawn by its own path (SmashRule.Seed), inside
/// the action's own range. The game's own random numbers go on as they were.
/// </summary>
internal static class SpikeWaits {
    /// <summary>The switch its twin turns off (a skipped bool method returns false): each game rolls its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsAlike() => true;

    /// <summary>Harmony prefix of WaitRandom.OnEnter.</summary>
    public static void EnterPrefix(WaitRandom __instance, out Random.State? __state) {
        __state = null;
        if (__instance.Fsm?.Owner is not PlayMakerFSM { } fsm || !fsm) return;
        var spike = fsm.transform;
        if (!StepFollows.WaitsAlike(spike.parent ? spike.parent.name : null, spike.name, fsm.FsmName) || !DrawsAlike()) return;
        __state = Random.state;
        Random.InitState(SmashRule.Seed((GameManager.SilentInstance?.sceneName ?? "") + "/" + PathOf(spike)) + spike.GetSiblingIndex());
    }

    /// <summary>Harmony postfix of WaitRandom.OnEnter: the game's own random numbers go on as they were.</summary>
    public static void EnterPostfix(Random.State? __state) {
        if (__state is { } state) Random.state = state;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
