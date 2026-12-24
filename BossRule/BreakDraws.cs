using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 sounds B; known-differences row 344, NOTES 3119) A breakable's pieces fly the same way in every game. A break
/// reaches every game (a player's swing through its copy, a boss's or a throw's through PropShare), but each game drew
/// its own angle and speed for each piece it flings (Breakable.FlingDebrisPart), and Dock_04's barrel rock rolled its own
/// 50% to hide (DeactivateRandomly, in its Start the next frame), so the rock flew up to 10 units off the other game's,
/// or in one game only, and hurt each player only where it flew on their screen. Now each piece draws by its room and
/// path (SmashRule.PieceSeed), and a piece that hides at random rolls by its breakable's as it wakes. Only those draws: the
/// break's money and item drops are still each game's own. The game's own random numbers go on as they were after.
/// </summary>
internal static class BreakDraws {
    /// <summary>The switch its twin turns off (a skipped bool method returns false): each game draws at random.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsAlike() => true;

    /// <summary>
    /// (0.7.1 world, NOTES 3231) The room's name is in the draws. By their paths alone the Dock Foremen's three barrel rocks
    /// hid on every visit, as in 19 other rooms. barrel_rocks+room's twin skips it: the path alone again.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SeedsRoom() => true;

    private static readonly AccessTools.FieldRef<Breakable, GameObject[]> FlingDrops =
        AccessTools.FieldRefAccess<Breakable, GameObject[]>("flingDrops");
    private static readonly AccessTools.FieldRef<Breakable, List<GameObject>> DebrisParts =
        AccessTools.FieldRefAccess<Breakable, List<GameObject>>("debrisParts");
    private static readonly AccessTools.FieldRef<Breakable, List<GameObject>> DebrisAlt =
        AccessTools.FieldRefAccess<Breakable, List<GameObject>>("debrisPartsAlt");

    /// <summary>
    /// (0.7.1 world, NOTES 3209) A flung lava rock's blast animates off camera too, as SSMP's followed copies' do
    /// (ThrownCopies.Animates): stopped there on its first frame, its hit box stayed on and wide, and broke Dock_04's pole in
    /// the game of the player who wasn't looking at it. As there, a clip that keys an event stays the game's own: off camera it
    /// would shake the camera (a Bomb Rock's). barrel_rocks+offcamera's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool AnimatesOffCamera() => true;

    /// <summary>Harmony prefix of Breakable.FlingDebrisPart: the piece draws by its own path (still in its breakable).
    /// </summary>
    public static void FlingPrefix(GameObject debrisPart, out Random.State? __state) {
        __state = null;
        if (debrisPart && debrisPart.GetComponent<FireballProjectile>()) {
            RockBreaks.Follow(debrisPart);
            foreach (var animator in !AnimatesOffCamera() ? [] : debrisPart.GetComponentsInChildren<Animator>(true)) {
                if (animator.runtimeAnimatorController is { } clips && !clips.animationClips.Any(c => c.events.Length > 0)) {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }
        }

        if (!DrawsAlike() || !debrisPart) return;
        __state = Random.state;
        Random.InitState(Seed(debrisPart.transform) + debrisPart.transform.GetSiblingIndex());
    }

    /// <summary>Harmony postfix of Breakable.FlingDebrisPart: the game's own random numbers go on as they were.</summary>
    public static void FlingPostfix(Random.State? __state) {
        if (__state is { } state) Random.state = state;
    }

    /// <summary>Harmony postfix of Breakable.Break and SetAlreadyBroken: a piece it woke (a fling drop, a debris part)
    /// that hides at random (DeactivateRandomly) rolls now, by the breakable's path, and its Start rolls no more.
    /// </summary>
    public static void WokePostfix(Breakable __instance) {
        if (!DrawsAlike()) return;
        var state = Random.state;
        Random.InitState(Seed(__instance.transform) + 1);
        foreach (var part in (FlingDrops(__instance) ?? []).Concat(DebrisParts(__instance) ?? [])
                     .Concat(DebrisAlt(__instance) ?? [])) {
            if (!part || !part.activeSelf || part.GetComponent<DeactivateRandomly>() is not { enabled: true } hides) continue;
            hides.enabled = false;
            if (Random.Range(1, 100) <= hides.deactivationChance) part.SetActive(false);
        }

        Random.state = state;
    }

    // the room every game there is in, not the scene the breakable came with (a boss's, loaded beside it)
    private static int Seed(Transform t) => SeedsRoom()
        ? SmashRule.PieceSeed(GameManager.SilentInstance?.sceneName ?? "", PathOf(t))
        : SmashRule.Seed(PathOf(t));

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
