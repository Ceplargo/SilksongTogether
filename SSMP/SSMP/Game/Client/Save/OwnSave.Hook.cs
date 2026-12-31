using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using GlobalEnums;
using MonoMod.RuntimeDetour;
using SSMP.Game.Server;
using SSMP.Ui;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

/// <summary>(coop, 0.7.3) The game's side of the save before a join.</summary>
internal sealed partial class OwnSave {
    /// <summary>What a player is told whose join failed after their hosting had stopped for it.</summary>
    internal const string HostingStopped = "You are in your own game, and no longer hosting.";

    /// <summary>Whether the friends' progress was written with the last save (ModServerManager.OnGameSave).</summary>
    internal static bool FriendsWritten = true;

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

    /// <summary>
    /// From the game's start on, in a session or not: count the game's saves, and write none of the host's game in a
    /// friend's (<see cref="Skips"/>). A skipped one is answered as saved, so the game's flows that wait for it go on.
    /// The game saves by itself at a bench, when a quest ends and on the way to the menu.
    /// </summary>
    internal static void Register(Func<bool> hosting, Func<bool> connected) {
        bool Skipped(int slot, Action<bool>? callback) {
            if (!Skips(hosting(), connected(), slot) || !SkipsFriendSaves()) return false;
            Logger.Info("Skipped the game's own save: this game is the host's world");
            callback?.Invoke(true);
            return true;
        }

        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        _saveHook ??= new Hook(
            typeof(global::GameManager).GetMethod(nameof(global::GameManager.SaveGame), any, null,
                [typeof(int), typeof(Action<bool>), typeof(bool), typeof(AutoSaveName)], null)!,
            (Action<global::GameManager, int, Action<bool>, bool, AutoSaveName> orig, global::GameManager self,
                    int slot, Action<bool>? callback, bool withAutoSave, AutoSaveName name) => {
                if (Skipped(slot, callback)) return;
                var draws = ModServerManager.OwnDraws();
                orig(self, slot, Counted(saved => {
                    if (saved && slot > 0) ModServerManager.SlotDraws = draws;  // (coop, 0.7.4) a friend's game has no slot
                    callback?.Invoke(saved);
                }), withAutoSave, name);
            }
        );
        _restorePointHook ??= new Hook(
            typeof(global::GameManager).GetMethod(nameof(global::GameManager.CreateRestorePoint), any, null,
                [typeof(int), typeof(AutoSaveName), typeof(Action<bool>)], null)!,
            (Action<global::GameManager, int, AutoSaveName, Action<bool>> orig, global::GameManager self, int slot,
                AutoSaveName name, Action<bool>? callback) => {
                if (!Skipped(slot, callback)) orig(self, slot, name, Counted(callback));
            }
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

    private static bool InGame(global::GameManager gm) =>
        gm.GameState is not (GameState.MAIN_MENU or GameState.INACTIVE);

    /// <summary>What the join does now, in the running game.</summary>
    /// <param name="hosting">Whether this player hosts.</param>
    internal Step Next(bool hosting) {
        var gm = global::GameManager.SilentInstance;
        var errorShown = HeedsFailure() && GenericMessageCanvas.IsActive;
        return Next(
            Time.realtimeSinceStartupAsDouble, OnlyOwnGame() && gm != null && gm.GameState == GameState.MAIN_MENU,
            !WaitsForMoment() || Allowed(gm), errorShown, Writing, hosting
        );
    }

    /// <summary>
    /// The game's own condition for the save of a quit at any moment (UIManager.EmergencyReturnToMainMenu), and neither
    /// on the way to the menu nor in a cutscene's or the quit's own scene.
    /// </summary>
    internal static bool Allowed(global::GameManager? gm) =>
        gm != null && HeroController.SilentInstance != null && gm.playerData is { } pd &&
        gm.GameState is GameState.PLAYING or GameState.PAUSED &&
        !pd.disablePause && !pd.disableSaveQuit && (InteractManager.BlockingInteractable == null || pd.atBench) &&
        gm.inputHandler.PauseAllowed && !ScenePreloader.HasPendingOperations && !gm.IsInSceneTransition &&
        !GenericMessageCanvas.IsActive && !MenuReturn.Leaving(gm) && gm.IsGameplayScene();

    /// <summary>The game's own save, with what its quit does first (GameManager.ReturnToMainMenu).</summary>
    internal void Begin() {
        Count++;
        FriendsWritten = true;
        Logger.Info("(coop) A join taken while playing: the player's own game is saved first");
        try {
            var gm = global::GameManager.instance;
            gm.AwardQueuedAchievements();
            gm.TimePasses();
            gm.SaveGame(saved => {
                Logger.Info($"(coop) The save before the join: {(saved ? "written" : "failed")}");
                Answered(saved && FriendsWritten || !HeedsFailure());
            });
        } catch (Exception e) {
            Logger.Error($"Could not save the player's own game before the join:\n{e}");
            Answered(false);
        }
    }

    // Each a check's twin switches off with a patch (CoopQA skip): it then reads false

    /// <summary>Whether a friend's game writes no save of the host's game.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SkipsFriendSaves() => true;

    /// <summary>Whether a join taken while playing saves first; off, as 0.7.2.1.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SavesFirst() => true;

    /// <summary>Whether a player who hosts stops that before they join; off, both worlds at once, as 0.7.2.1.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool StopsHosting() => true;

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
