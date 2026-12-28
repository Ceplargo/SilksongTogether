using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using GlobalEnums;
using MonoMod.RuntimeDetour;
using SSMP.Ui;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

/// <summary>(coop, 0.7.3) The game's side of the save before a join.</summary>
internal sealed partial class OwnSave {
    /// <summary>What a player whose join is called off is told.</summary>
    internal const string Refusal =
        "Your game could not be saved, so you did not join. Quit to the menu and join from there.";

    /// <summary>What a player who hosts and takes a join is told.</summary>
    internal const string HostRefusal =
        "You are hosting, so you did not join. To stop hosting, quit to the menu. Then join from there.";

    /// <summary>How many saves a join began since the game started. Read by CoopQA.</summary>
    internal static int Count;

    /// <summary>The game's saves and restore points begun and not answered yet.</summary>
    private static int _writing;

    private static Hook? _saveHook, _restorePointHook;

    /// <summary>
    /// Whether a save is still being written. The game writes one in the background from its live values, so the host's
    /// values, put on meanwhile, would go into the player's own slot.
    /// </summary>
    internal static bool Writing {
        [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
        get => Volatile.Read(ref _writing) > 0;
    }

    /// <summary>Count the game's saves from its start on.</summary>
    internal static void Register() {
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        _saveHook ??= new Hook(
            typeof(global::GameManager).GetMethod(nameof(global::GameManager.SaveGame), any, null,
                [typeof(int), typeof(Action<bool>), typeof(bool), typeof(AutoSaveName)], null)!,
            (Action<global::GameManager, int, Action<bool>, bool, AutoSaveName> orig, global::GameManager self,
                    int slot, Action<bool>? callback, bool withAutoSave, AutoSaveName name) =>
                orig(self, slot, Counted(callback), withAutoSave, name)
        );
        _restorePointHook ??= new Hook(
            typeof(global::GameManager).GetMethod(nameof(global::GameManager.CreateRestorePoint), any, null,
                [typeof(int), typeof(AutoSaveName), typeof(Action<bool>)], null)!,
            (Action<global::GameManager, int, AutoSaveName, Action<bool>> orig, global::GameManager self, int slot,
                AutoSaveName name, Action<bool>? callback) => orig(self, slot, name, Counted(callback))
        );
    }

    private static Action<bool> Counted(Action<bool>? callback) {
        Interlocked.Increment(ref _writing);
        return saved => {
            Interlocked.Decrement(ref _writing);
            callback?.Invoke(saved);
        };
    }

    /// <summary>Whether the player is in a save of their own (<see cref="Needed"/>).</summary>
    internal static bool InOwnGame(bool connected) {
        var gm = global::GameManager.SilentInstance;
        return gm != null && (!OnlyOwnGame() || Needed(InGame(gm), gm.profileID, connected));
    }

    /// <summary>Whether this player hosts and stays (<see cref="HostStays"/>), in the running game.</summary>
    internal static bool HostStaysHere(bool hosting) {
        var gm = global::GameManager.SilentInstance;
        return KeepsHosts() && gm != null && HostStays(hosting, InGame(gm));
    }

    private static bool InGame(global::GameManager gm) =>
        gm.GameState is not (GameState.MAIN_MENU or GameState.INACTIVE);

    /// <summary>What the join does now, in the running game.</summary>
    internal Step Next() {
        var gm = global::GameManager.SilentInstance;
        var errorShown = HeedsFailure() && GenericMessageCanvas.IsActive;
        return Next(
            Time.realtimeSinceStartupAsDouble, OnlyOwnGame() && gm != null && gm.GameState == GameState.MAIN_MENU,
            !WaitsForMoment() || Allowed(gm), errorShown, Writing
        );
    }

    /// <summary>
    /// The game's own condition for the save of a quit at any moment (UIManager.EmergencyReturnToMainMenu), and neither
    /// on the way to the menu nor in a cutscene's or the quit's own scene.
    /// </summary>
    private static bool Allowed(global::GameManager? gm) =>
        gm != null && HeroController.SilentInstance != null && gm.playerData is { } pd &&
        gm.GameState is GameState.PLAYING or GameState.PAUSED &&
        !pd.disablePause && !pd.disableSaveQuit && (InteractManager.BlockingInteractable == null || pd.atBench) &&
        gm.inputHandler.PauseAllowed && !ScenePreloader.HasPendingOperations && !gm.IsInSceneTransition &&
        !GenericMessageCanvas.IsActive && !MenuReturn.Leaving(gm) && gm.IsGameplayScene();

    /// <summary>The game's own save, with what its quit does first (GameManager.ReturnToMainMenu).</summary>
    internal void Begin() {
        Count++;
        Logger.Info("(coop) A join taken while playing: the player's own game is saved first");
        try {
            var gm = global::GameManager.instance;
            gm.AwardQueuedAchievements();
            gm.TimePasses();
            gm.SaveGame(saved => {
                Logger.Info($"(coop) The save before the join: {(saved ? "written" : "failed")}");
                Answered(saved || !HeedsFailure());
            });
        } catch (Exception e) {
            Logger.Error($"Could not save the player's own game before the join:\n{e}");
            Answered(false);
        }
    }

    // Each a check's twin switches off with a patch (CoopQA skip): it then reads false

    /// <summary>Whether a join taken while playing saves first; off, as 0.7.2.1.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SavesFirst() => true;

    /// <summary>Whether a player who hosts stays when they take a join.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsHosts() => true;

    /// <summary>Whether only the player's own game is saved, not the menu's or the host's world.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool OnlyOwnGame() => true;

    /// <summary>Whether a join waits for a moment the game allows a quit in.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WaitsForMoment() => true;

    /// <summary>Whether a failed save calls the join off.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HeedsFailure() => true;
}
