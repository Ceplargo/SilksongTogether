using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace BossRule;

/// <summary>
/// (0.7.1 sounds B; known-differences row 344, NOTES 3119) A breakable's pieces fly the same way in every game. A break
/// reaches every game (a player's swing through its copy, a boss's or a throw's through PropShare), but each game drew
/// its own angle and speed for each piece it flings (Breakable.FlingDebrisPart), and Dock_04's barrel rock rolled its own
/// 50% to hide (DeactivateRandomly, in its Start the next frame), so the rock flew up to 10 units off the other game's,
/// or in one game only, and hurt each player only where it flew on their screen. Now each piece draws by its room and
/// path (SmashRule.PieceSeed), a lava rock also by the visit's number (Number), and a piece that hides at random rolls by
/// its breakable's as it wakes. Only those draws: the
/// break's money and item drops are still each game's own. The game's own random numbers go on as they were after.
/// </summary>
internal static class BreakDraws {
    /// <summary>The switch its twin turns off (a skipped bool method returns false): each game draws at random.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsAlike() => true;

    /// <summary>
    /// (0.7.2, NOTES 3440) A lava rock draws by a number the room's players share too, new each time the room loads, so a
    /// barrel that throws its rock on one visit may not on the next, as in the game alone. barrel_rocks+anew's twin skips it:
    /// each barrel does the same on every visit. The other pieces need no number: a room that loads with props broken lays
    /// them out before one could arrive.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsAnew() => true;

    /// <summary>Sends to the room's other players, and whether one is in this game's room; set by the client add-on.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? Company;

    private const float AskAgain = 0.25f;
    private const int Asks = 8;
    private static readonly VisitNumbers Visits = new();
    private static int _number, _room, _asked;
    private static float _loaded, _next;
    private static bool _heard, _company, _ahead;  // ahead: the visit began, and the game is not in its room yet
    private static string _name = "";

    /// <summary>(0.7.4) The number the room's players share for this visit.</summary>
    public static int Number => _number;

    /// <summary>(0.7.4) The switch same_picks+load's twin turns off: a player who comes in has the number only after their
    /// room loaded.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KnownBefore() => true;

    /// <summary>(0.7.4) A scene has loaded, before its scripts start: the room this player goes into begins a visit.</summary>
    public static void SceneLoaded(Scene scene, LoadSceneMode mode) {
        if (GameManager.SilentInstance is { } game && scene.name == game.nextSceneName) {
            NewVisit(scene);
            _ahead = true;
        }
    }

    private static void NewVisit(Scene scene) {  // a room loaded again (a respawn in it) counts as a new visit
        if (_name != "") {
            Visits.Leave(_name, _number, _company);
            if (!_company) Send?.Invoke(_name, DrawNumber.Text(DrawNumber.Told, DrawNumber.Empty));
        }

        (_room, _asked, _loaded, _next, _heard, _company) = (scene.handle, 0, Time.unscaledTime, 0f, false, false);
        _name = GameManager.GetBaseSceneName(scene.name);
        var fresh = Guid.NewGuid().GetHashCode() & int.MaxValue;  // not the game's own random numbers
        _number = KnownBefore() ? Visits.Enter(_name, fresh) : fresh;
        SharedPicks.NewRoom();
        Send?.Invoke(_name, DrawNumber.Text(DrawNumber.Told, _number));
    }

    /// <summary>Once per frame: a new number as a room loads, asked against the other players' as soon as one is here.</summary>
    public static void Tick() {
        if (GameManager.SilentInstance is not { } game || string.IsNullOrEmpty(game.sceneName)) return;
        var scene = SceneManager.GetSceneByName(game.sceneName);
        if (!scene.isLoaded) return;
        if (_ahead && scene.handle != _room) return;
        _ahead = false;
        if (scene.handle != _room) NewVisit(scene);
        _company = Company?.Invoke() == true;
        if (_heard || _asked >= Asks || Time.unscaledTime < _next || !_company) return;
        _asked++;
        _next = Time.unscaledTime + AskAgain;
        Send?.Invoke(game.sceneName, DrawNumber.Text(DrawNumber.Ask, _number));
    }

    /// <summary>(0.7.4) Another player's number for the room they loaded, or left empty: kept in any room.</summary>
    public static void KeepTold(string room, string text) {
        if (DrawNumber.ReadTold(text) is { } number) Visits.Told(room, number);
    }

    /// <summary>Another player's number, for this game's room; false for any other text.</summary>
    public static bool Heard(string room, string text) {
        if (DrawNumber.Hear(_number, text) is not { } heard) return false;
        if (room != GameManager.SilentInstance?.sceneName || SceneManager.GetSceneByName(room).handle != _room) return true;
        if (!_heard) Debug.Log($"[BossRule] Break draws in {room}: {heard.Number}, {Time.unscaledTime - _loaded:0.00} s after it loaded");
        (_number, _heard) = (heard.Number, true);
        if (heard.Reply is { } reply) Send?.Invoke(room, reply);
        return true;
    }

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
        Random.InitState(Seed(debrisPart.transform, debrisPart) + debrisPart.transform.GetSiblingIndex());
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
        Random.InitState(Seed(__instance.transform, null) + 1);
        foreach (var part in (FlingDrops(__instance) ?? []).Concat(DebrisParts(__instance) ?? [])
                     .Concat(DebrisAlt(__instance) ?? [])) {
            if (!part || !part.activeSelf || part.GetComponent<DeactivateRandomly>() is not { enabled: true } hides) continue;
            hides.enabled = false;
            var others = Random.state;
            var rock = part.GetComponent<FireballProjectile>();
            if (rock) Random.InitState(Seed(__instance.transform, part) + 1);
            if (Random.Range(1, 100) <= hides.deactivationChance) part.SetActive(false);
            if (rock) Random.state = others;
        }

        Random.state = state;
    }

    // the room every game there is in, not the scene the breakable came with (a boss's, loaded beside it)
    private static int Seed(Transform t, GameObject? piece) =>
        DrawNumber.RockSeed(GameManager.SilentInstance?.sceneName ?? "", PathOf(t),
            piece && piece!.GetComponent<FireballProjectile>() && DrawsAnew() ? _number : 0);

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
