using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (optimization fix J) Every component of a type in the loaded room scenes, for the timed looks of CutsceneFollower,
/// FreeStarts, TollFollow, FightFollow, Spectate, ArenaWaves, ArenaWins, MazeFollow, ClockFollow, StepFollow, GroundBells, GroundPins and SceneObjects (0.7.2) (HiddenAreas' masks list themselves since fix C). FindObjectsByType walks every object the game holds, and late in a
/// long session the game's own effect pool (GlobalPool, in DontDestroyOnLoad) holds tens of thousands: each look took 25 to
/// 75 ms, and together they froze both games about every 0.5 s in plan2's boss block (test PC job 62: 119 freezes of
/// 0.1 s or more in her 40 s fight, 1 with the four looks off). The rooms' own objects are all those looks want.
/// shortcut: DontDestroyOnLoad's objects (the hero, the pool) are not looked in; a catalog entry that names one would
/// need them added. FromRooms skipped gives FindObjectsByType, as before.
/// </summary>
internal static class RoomScan {
    public static List<T> All<T>(bool inactive = false) where T : Component {
        if (!FromRooms()) {
            return [..Object.FindObjectsByType<T>(inactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
                FindObjectsSortMode.None)];
        }

        var found = new List<T>();
        var each = new List<T>();
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects()) {
                root.GetComponentsInChildren(inactive, each);
                found.AddRange(each);
            }
        }

        return found;
    }

    private const float SharedS = 1f;
    private static int _loads;

    static RoomScan() => SceneManager.sceneLoaded += (_, _) => _loads++;

    private static class Last<T> where T : Component {
        public static readonly (List<T> Found, float At, int Loads)[] Looks = [([], -SharedS, -1), ([], -SharedS, -1)];
    }

    /// <summary>
    /// (0.7.4) All's list, one look a second for everyone who asks, and a new one once a scene has loaded: each look makes
    /// 15 to 35 KB of garbage, and the arenas' follows alone looked seven times a second in a friend's game (NOTES 4207).
    /// One made since the look comes up to a second late. The list is never changed: do not change it either.
    /// </summary>
    public static List<T> Shared<T>(bool inactive = false) where T : Component {
        ref var last = ref Last<T>.Looks[inactive ? 1 : 0];
        if (last.Loads != _loads || Time.unscaledTime >= last.At + SharedS) {
            last = (All<T>(inactive), Time.unscaledTime, _loads);
        } else if (last.Found.Exists(c => !c)) {
            last.Found = last.Found.FindAll(c => c);
        }

        return last.Found;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FromRooms() => true;
}
