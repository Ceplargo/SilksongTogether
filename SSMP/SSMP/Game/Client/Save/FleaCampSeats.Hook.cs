using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Random = UnityEngine.Random;

namespace SSMP.Game.Client.Save;

internal static partial class FleaCampSeats {
    private static Hook? _startHook;
    private static Hook? _randomChildHook;
    private static Hook? _cagesHook;

    /// <summary>
    /// Hook the camp's pick. A hook that fails (a game update renamed the method) is logged, and each game picks its own
    /// seats as before.
    /// </summary>
    public static void Register() {
        try {
            _startHook ??= new Hook(
                typeof(SavedFleaActivator).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance)!, Start
            );
            _randomChildHook ??= new Hook(
                typeof(ActivateRandomChild).GetMethod(nameof(ActivateRandomChild.DoActivateRandomChildren))!,
                ActivateRandomChildInCamp
            );
            _cagesHook ??= new Hook(
                typeof(ActivateRandomChildren).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)!, Cage
            );
        } catch (Exception e) {
            Logger.Error($"Could not hook the flea camp's seats, each game picks its own:\n{e}");
        }
    }

    /// <summary>Take the hook off.</summary>
    public static void Deregister() {
        _startHook?.Dispose();
        _randomChildHook?.Dispose();
        _cagesHook?.Dispose();
        _startHook = _randomChildHook = _cagesHook = null;
    }

    /// <summary>Whether the camp's pick is seeded by the camp, so every game seats the fleas alike.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool SeatsFleasAlike() => true;

    /// <summary>Whether the pick of Bay_Fort_12's caged gulls is seeded too, so every game shows the same ones.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a twin switches it off with a patch
    private static bool CagesGullsAlike() => true;

    /// <summary>
    /// (0.7.3) The caged gulls of Bay_Fort_12: the game picks which are out from the room's own random numbers
    /// (GameManager.SceneSeededRandom), whose seed each game draws for itself.
    /// shortcut: the same gulls at every visit; send the scene host's seed if a pick ever has to vary
    /// </summary>
    private static void Cage(Action<ActivateRandomChildren> orig, ActivateRandomChildren self) {
        var game = global::GameManager.instance;
        if (!CagesGullsAlike() || self.name != "Caged Grolls" || game == null) {
            orig(self);
            return;
        }

        var kept = game.SceneSeededRandom;
        var random = typeof(global::GameManager).GetProperty(nameof(global::GameManager.SceneSeededRandom))!;
        random.SetValue(game, new System.Random(Seed(self.gameObject.scene.name, self.name)));
        try {
            orig(self);
        } finally {
            random.SetValue(game, kept);
        }
    }

    private static void Start(Action<SavedFleaActivator> orig, SavedFleaActivator self) {
        if (!SeatsFleasAlike()) {
            orig(self);
            return;
        }

        Seeded(
            Seed(self.gameObject.scene.name, self.name), () => Random.state, s => Random.state = s, Random.InitState,
            () => orig(self)
        );
    }

    /// <summary>
    /// A random child switched on inside a flea camp (whether its giant flea is awake or asleep), seeded as the seats
    /// are; one anywhere else picks as before.
    /// </summary>
    private static void ActivateRandomChildInCamp(Action<ActivateRandomChild> orig, ActivateRandomChild self) {
        if (!SeatsFleasAlike() || self.GetComponentInParent<SavedFleaActivator>(true) == null) {
            orig(self);
            return;
        }

        Seeded(
            Seed(self.gameObject.scene.name, self.name), () => Random.state, s => Random.state = s, Random.InitState,
            () => orig(self)
        );
    }
}
