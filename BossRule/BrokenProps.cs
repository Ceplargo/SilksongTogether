using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7.1 world; NOTES 3207) A pot, barrel or crate that is broken shows broken to a player who comes into the room later.
/// The game saves only some of its Breakables (their PersistentBoolItem, shared already); the rest are whole again each
/// time a room loads, so the late player saw, and hit, props the other player had broken. Now a game that comes into a
/// room where another player is asks for them, once its own props are up and it is among the room's players (a break
/// after that reaches it by itself), and each game there answers. It then takes the game's own "already broken" look
/// (Breakable.SetAlreadyBroken): no sound, no flying pieces, nothing given, no hit taken. A prop whose break gives the
/// player something stays whole for them, as before. The answers don't hang on who runs the room, so a room that changes
/// hands loses nothing.
/// While both are in the room a break reaches the other game as the copy of the swing, sent once: a lost packet, or a freeze
/// that let the swinger's own needle miss, left a prop broken on one screen only (NOTES 3232). So each game also names what
/// broke in it a moment later (BrokenNews), and one that still has it whole takes the same quiet look.
/// (0.7.3, NOTES 3667) The wheel of a Sea of Sorrow airship takes its ship down with it. Each game counted the hits on it
/// alone, so the ship went down seconds apart; now its break is named at once, and the other game breaks its own.
/// </summary>
internal static class BrokenProps {
    public const string AskPrefix = "Broken props? ", TellPrefix = "Broken props: ", NewsPrefix = "Props broke: ";
    private const float FirstLook = 0.3f, AskAgain = 1f;
    private const int Asks = 5;

    /// <summary>Sends to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>This game's player name, and whether another player is in its room; set by the client add-on.</summary>
    public static Func<string>? Username;
    public static Func<bool>? Company;

    private static readonly AccessTools.FieldRef<Breakable, PersistentBoolItem> Saved =
        AccessTools.FieldRefAccess<Breakable, PersistentBoolItem>("persistent");
    private static readonly AccessTools.FieldRef<Breakable, PersistentBoolItem> SilkSaved =
        AccessTools.FieldRefAccess<Breakable, PersistentBoolItem>("silkDropsPersistent");
    private static readonly AccessTools.FieldRef<Breakable, bool> IsBroken =
        AccessTools.FieldRefAccess<Breakable, bool>("isBroken");

    // each prop with where it stood as it was first seen
    private static readonly List<Breakable> Props = [];
    private static readonly List<(string Name, float X, float Y)> Places = [];
    private static readonly BrokenNews News = new();
    private static int _room, _scenes;
    private static float _next;
    private static int _asked;
    private static bool _looked, _answered, _eggs;

    /// <summary>Once per frame: a room's props as it has loaded, then the ask.</summary>
    public static void Tick() {
        if (GameManager.SilentInstance is not { } game || string.IsNullOrEmpty(game.sceneName)) return;
        var scene = SceneManager.GetSceneByName(game.sceneName);
        if (!scene.isLoaded) return;
        if (scene.handle != _room) {  // a room loaded again (a respawn in it) has new props
            _room = scene.handle;
            _scenes = 0;
            Props.Clear();
            Places.Clear();
            News.Clear();
        }

        if (News.Waiting) {  // most frames nothing does: no list made
            var due = News.Due(Time.unscaledTime).Where(i => Props[i] && Props[i].IsBroken).Select(i => Places[i]).ToList();
            if (due.Count > 0 && Company?.Invoke() == true) {  // one who comes in later asks
                foreach (var text in BrokenPropsRule.Write("room", due)) Send?.Invoke(game.sceneName, NewsPrefix + text);
            }
        }

        var scenes = 17;  // the room's own scene and the ones it loads beside it, which can come a moment later
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            if (SceneManager.GetSceneAt(i) is { isLoaded: true } loaded) scenes = scenes * 31 + loaded.handle;
        }

        if (scenes != _scenes) (_scenes, _next, _asked, _looked, _answered) = (scenes, Time.unscaledTime + FirstLook, 0, false, false);

        if (Time.unscaledTime < _next) return;
        if (!_looked) {  // past each prop's Start, which takes the ones in the background out
            _looked = true;
            _eggs = EggBreaks.Here();
            foreach (var b in RoomScan.All<Breakable>(true).Where(b => !Saved(b) && !SilkSaved(b) && !b.GetComponent<PersistentBoolItem>())
                         .Except(Props).ToList()) {
                Props.Add(b);
                var at = (b.name, b.transform.position.x, b.transform.position.y);
                var was = PropGives.Crashes(b) ? BrokenPropsRule.Pick(Places, at, reach: BrokenPropsRule.Bob) : -1;
                Places.Add(was < 0 ? at : Places[was]);
            }
        }

        if (_answered || _asked >= Asks || Props.Count == 0 && !_eggs || !Shares() || Company?.Invoke() != true) return;
        _asked++;
        _next = Time.unscaledTime + AskAgain;
        Send?.Invoke(game.sceneName, AskPrefix + Username?.Invoke());
    }

    /// <summary>(0.7.3) Something of the room was made anew (ShipsBack): its props are listed too.</summary>
    public static void LookAgain() => (_looked, _next) = (false, Time.unscaledTime + FirstLook);

    /// <summary>A player who came into this room asks: this game's broken props go back.</summary>
    public static void Asked(string room, string asker) {
        if (!Shares() || !_looked) return;  // not yet looked: this game came in as late, and the ask comes again
        var broken = Props.Select((b, i) => (b, i)).Where(p => p.b && p.b.IsBroken).Select(p => Places[p.i]);
        foreach (var text in BrokenPropsRule.Write(asker, broken)) Send?.Invoke(room, TellPrefix + text);
    }

    /// <summary>The answer: this game's props of those places are broken too, but for one that would give something.
    /// </summary>
    public static void Told(string text) {
        if (!Shares() || BrokenPropsRule.Read(text) is not { } told || told.Asker != Username?.Invoke()) return;
        _answered = true;
        Show(told.Broken);
    }

    /// <summary>Another player's game names what broke in it a moment ago: what is still whole here is broken too.</summary>
    public static void Heard(string room, string text) {
        if (Shares() && SharesLive() && room == GameManager.SilentInstance?.sceneName &&
            BrokenPropsRule.Read(text) is { } told) Show(told.Broken);
    }

    /// <summary>Harmony prefix and postfix of Breakable.Break: a prop of this room's list broke here.</summary>
    public static void BreakPrefix(Breakable __instance, out bool __state) => __state = !__instance.IsBroken;

    public static void BreakPostfix(Breakable __instance, bool __state) {
        if (!__state || !__instance.IsBroken || !Shares() || !SharesLive()) return;
        var i = Props.IndexOf(__instance);
        if (i < 0) return;
        if (!CrashesShips() || !PropGives.Crashes(__instance)) News.Broke(i, Time.unscaledTime);
        else if (Company?.Invoke() == true) Send?.Invoke(GameManager.SilentInstance.sceneName, NewsPrefix + BrokenPropsRule.Write("room", [Places[i]])[0]);
    }

    private static void Show(List<(string Name, float X, float Y)> broken) {
        foreach (var sent in broken) {
            var i = BrokenPropsRule.Pick(Places, sent, n => Props[n] && (Props[n].IsBroken || Props[n].gameObject.activeInHierarchy));
            if (i >= 0) News.Known(i);
            var prop = i < 0 ? null : Props[i];
            var why = !prop ? "no such prop here" : prop!.IsBroken ? "broken here already"
                : !prop.gameObject.activeInHierarchy ? "not out here" : PropGives.What(prop);
            if (prop && !prop!.IsBroken && prop.gameObject.activeInHierarchy && CrashesShips() && PropGives.Crashes(prop)) {
                prop.BreakSelf();
                why = "broken here, its ship going down";
            } else if (prop && prop!.IsBroken && PropGives.Crashes(prop)) {
                ShipsBack.DownAgain(prop);
            } else if (why == null) {
                IsBroken(prop!) = true;
                prop!.SetAlreadyBroken();
            }

            Debug.Log($"[BossRule] Broken prop {sent.Name} ({sent.X:0.0}, {sent.Y:0.0}): {why ?? "shown broken"}");
        }
    }

    /// <summary>The switch its twin turns off (a skipped bool method returns false): each game's props are its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>The switch airship_wheel's twin turns off: a ship goes down in the game that broke its wheel only.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CrashesShips() => true;

    /// <summary>The switch broken_props+live turns off: a break in one game only stays so until one comes in again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SharesLive() => true;
}
