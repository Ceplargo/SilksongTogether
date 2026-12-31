using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4160) What a room's own scripts pick at random (a wait's length, a way to turn, a clip) is the same in
/// every game of the room's players. Each game drew its own, so somebody who walks to and fro, or a thing that waits a
/// random time, did something else on each screen. Now each pick draws by the visit's number (BreakDraws), which pick of
/// the room it is and how many times it was made before (PickRule); a player who comes in gets the counts from the game
/// that runs the room. The game's own random numbers go on as they were after. Not for enemies and what SSMP copies
/// (the game that runs the room decides those), the hero, minigames, things made as they are needed and
/// what a script throws out (SpawnRandomObjects: coins and pieces).
/// </summary>
internal static class SharedPicks {
    /// <summary>The switch its twin turns off: each game draws its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PicksAlike() => true;

    /// <summary>Sends to the room's other players, whether one is here, whether this game runs the room, and its name;
    /// set by the client add-on.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? Company, SceneHost;
    public static Func<string?>? Username;

    // pick at random as they are entered, by their code and not their name
    private static readonly string[] ByCode = ["BoolTestDelayV2", "ArrayShuffle", "WalkLeftRight"];
    private static readonly string[] Always = ["Hero_Hornet", "_GameCameras", "_UIManager", "_GameManager", "Inventory"];

    /// <summary>A player who comes in asks this long after their room loaded: until then each script sets itself up, and
    /// its first picks are the ones it made first in the other game too.</summary>
    private const float SetUp = 1f;

    private const float AskAgain = 0.5f;
    private const int Asks = 5;
    private static readonly PickCounts Counts = new();
    private static readonly Dictionary<FsmStateAction, int?> Keys = [];  // null: each game's own
    private static readonly HashSet<Type> Picks = [];
    private static readonly Func<GameObject, GameObject?>? CopyOf = SsmpEntity("CopyOf"), OriginalOf = SsmpEntity("OriginalOf");
    private static bool _on, _told;
    private static int _asked;
    private static float _next, _askedAt;

    /// <summary>Patches each action that picks at random as it is entered.</summary>
    public static void Patch(Harmony harmony) {
        var done = new HashSet<Type>();
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(HutongGames.PlayMaker.Actions.WaitRandom).Assembly)
                     .Concat(AccessTools.GetTypesFromAssembly(typeof(HeroController).Assembly)).Distinct()
                     .Where(t => t.IsSubclassOf(typeof(FsmStateAction)) && !t.IsAbstract && !t.Name.StartsWith("SpawnRandom") &&
                                 (t.Name.Contains("Random") || ByCode.Contains(t.Name)))) {
            var enter = AccessTools.Method(type, nameof(FsmStateAction.OnEnter));
            if (enter.DeclaringType == typeof(FsmStateAction) || enter.DeclaringType!.ContainsGenericParameters) continue;
            Picks.Add(type);
            if (!done.Add(enter.DeclaringType)) continue;
            harmony.Patch(enter, prefix: new HarmonyMethod(typeof(SharedPicks), nameof(Before)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(SharedPicks), nameof(After)));
        }
    }

    /// <summary>A room has loaded, before its scripts start: the picks are counted anew.</summary>
    public static void NewRoom() {
        Counts.Clear();
        Keys.Clear();
        (_told, _asked, _next) = (false, 0, Time.unscaledTime + SetUp);
        SharedStarts.NewRoom();
    }

    /// <summary>Once per frame: a player who came in asks for the counts until they are told.</summary>
    public static void Tick(bool connected) {
        _on = connected && PicksAlike();
        if (_on && SceneHost?.Invoke() == true) SharedStarts.ReadAhead();
        if (!_on || _told || _asked >= Asks || Time.unscaledTime < _next || Company?.Invoke() != true) return;
        if (SceneHost?.Invoke() != false) {  // its own are the room's
            _told = true;
            return;
        }

        _asked++;
        _askedAt = Time.unscaledTime;
        _next = Time.unscaledTime + AskAgain;
        Send?.Invoke(GameManager.instance.sceneName, PickCounts.Ask + Username?.Invoke());
    }

    /// <summary>A player's ask, answered by the game that runs the room, or the counts for this one; false for any other
    /// text.</summary>
    public static bool Heard(string room, string text) {
        var ask = text.StartsWith(PickCounts.Ask);
        if (!ask && !text.StartsWith(PickCounts.Tell) && !text.StartsWith(StartWord.Tell)) return false;
        if (!_on || room != GameManager.SilentInstance?.sceneName) return true;
        if (SharedStarts.Heard(text, Username?.Invoke(), _askedAt)) return true;
        if (!ask) _told |= Counts.Take(text, Username?.Invoke());
        else if (SceneHost?.Invoke() == true) {
            var asker = text.Substring(PickCounts.Ask.Length);
            foreach (var word in Counts.Write(asker).Concat(SharedStarts.Tell(asker))) Send?.Invoke(room, word);
        }

        return true;
    }

    private static void Before(FsmStateAction __instance, out Random.State? __state) {
        __state = null;
        if (!_on || !Picks.Contains(__instance.GetType()) || __instance.Owner == null) return;
        if (Key(__instance) is not { } pick || Copied(__instance.Owner.transform)) return;
        __state = Random.state;
        Random.InitState(PickRule.Seed(BreakDraws.Number, pick, Counts.Next(pick)));
    }

    // a finalizer, so a pick that throws puts the game's own random numbers back too
    private static void After(Random.State? __state) {
        if (__state is { } state) Random.state = state;
    }

    private static int? Key(FsmStateAction action) {
        if (!Keys.TryGetValue(action, out var key)) Keys[action] = key = KeyOf(action.Owner, action.Fsm.Name, action.State.Name, Array.IndexOf(action.State.Actions, action));
        return key;
    }

    /// <summary>Whether an action picks at random.</summary>
    public static bool Is(FsmStateAction action) => Picks.Contains(action.GetType());

    /// <summary>A script's own key, the same in every game; null for one whose picks are each game's own.</summary>
    public static int? ScriptKey(PlayMakerFSM on) => KeyOf(on.gameObject, on.FsmName, "", -1);

    /// <summary>How often each pick of a script was made on this visit.</summary>
    public static IEnumerable<(int Key, int Times)> Made(PlayMakerFSM on) => on.FsmStates.SelectMany(s => s.Actions).Where(Is)
        .Select(Key).OfType<int>().Select(key => (key, Counts[key])).Where(p => p.Item2 > 0);

    /// <summary>The same counts, told by the game that runs the room. With a state: as they were before it was entered there,
    /// so that entering it here draws the same.</summary>
    public static void SetMade(Dictionary<int, int> made, FsmState? entered) {
        foreach (var (key, times) in made) Counts[key] = times;
        foreach (var key in (entered?.Actions ?? []).Where(Is).Select(Key).OfType<int>()) {
            if (Counts[key] > 0) Counts[key]--;
        }
    }

    private static int? KeyOf(GameObject on, string fsm, string state, int action) {
        var t = on.transform;
        var (path, order) = ("", "");
        for (var up = t; up != null; up = up.parent) (path, order) = (up.name + "/" + path, up.GetSiblingIndex() + "/" + order);
        if (on.scene.name == "DontDestroyOnLoad" || Always.Any(t.root.name.StartsWith) || PickRule.Own(path) ||
            t.GetComponentInParent<HealthManager>(true) != null) return null;
        return PickRule.Key(on.scene.name, path, order, fsm, state, action);
    }

    // asked at each pick: SSMP takes a thing over some time after the room loads
    public static bool Copied(Transform t) {
        for (; t != null; t = t.parent) {
            if (CopyOf?.Invoke(t.gameObject) != null || OriginalOf?.Invoke(t.gameObject) != null) return true;
        }

        return false;
    }

    private static Func<GameObject, GameObject?>? SsmpEntity(string method) =>
        AccessTools.Method(typeof(SSMP.Api.Client.ClientAddon).Assembly.GetType("SSMP.Game.Client.Entity.Entity"), method) is { } found
            ? AccessTools.MethodDelegate<Func<GameObject, GameObject?>>(found) : null;
}
