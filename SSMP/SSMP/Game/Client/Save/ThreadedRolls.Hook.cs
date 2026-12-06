using System;
using System.Collections.Generic;
using System.Reflection;
using MonoMod.RuntimeDetour;
using UnityEngine;
using UnityEngine.SceneManagement;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

internal static partial class ThreadedRolls {
    private static readonly HarmonyLib.AccessTools.FieldRef<BlackThreadState, bool> WorldRef =
        HarmonyLib.AccessTools.FieldRefAccess<BlackThreadState, bool>("isBlackThreadWorld");

    private static readonly HarmonyLib.AccessTools.FieldRef<BlackThreadState, bool> ThreadedRef =
        HarmonyLib.AccessTools.FieldRefAccess<BlackThreadState, bool>("isThreaded");

    private static readonly HarmonyLib.AccessTools.FieldRef<BlackThreadState, bool> ForceRef =
        HarmonyLib.AccessTools.FieldRefAccess<BlackThreadState, bool>("force");

    private static readonly HarmonyLib.AccessTools.FieldRef<BlackThreadState, bool> WillRef =
        HarmonyLib.AccessTools.FieldRefAccess<BlackThreadState, bool>("willBeThreaded");

    private static readonly HarmonyLib.AccessTools.FieldRef<BlackThreadState, PlayMakerFSM> SingRef =
        HarmonyLib.AccessTools.FieldRefAccess<BlackThreadState, PlayMakerFSM>("singFsm");

    /// <summary>The setup, called through every hook on it (SetupHealth's included) when a held one goes on.</summary>
    private static readonly MethodInfo? Setup =
        typeof(BlackThreadState).GetMethod("SetupThreaded", BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>How often the shared rolls of loaded rooms are compared with the save (a threaded enemy's death sets its
    /// roll false), in seconds.</summary>
    private const float WatchSeconds = 0.25f;

    private static Hook? _setupHook;
    private static Func<bool> _connected = () => false;
    private static Func<bool> _roleKnown = () => false;
    private static Func<bool> _sceneHost = () => false;
    private static Action<ushort, byte[]> _send = (_, _) => { };

    /// <summary>True while a held setup goes on through the hooks, so this hook lets it through.</summary>
    private static bool _going;

    private static readonly List<(BlackThreadState State, bool IsFirst, float Since)> Held = [];

    /// <summary>The shared roll keys of the rooms this game set up, with the value last seen.</summary>
    private static readonly Dictionary<PersistentItemKey, bool?> Watched = new();

    private static float _nextWatch;

    /// <summary>Hook the setup. A hook that fails (a game update renamed it) is logged, and each game rolls its own.</summary>
    public static void Register(
        Func<bool> connected, Func<bool> roleKnown, Func<bool> sceneHost, Action<ushort, byte[]> send
    ) {
        _connected = connected;
        _roleKnown = roleKnown;
        _sceneHost = sceneHost;
        _send = send;
        try {
            _setupHook ??= new Hook(Setup!, OnSetup);
        } catch (Exception e) {
            Logger.Error($"Could not hook the Black Thread roll, each game rolls its own:\n{e}");
        }
    }

    /// <summary>Take the hook off; held setups go on as the game alone has them.</summary>
    public static void Deregister() {
        _setupHook?.Dispose();
        _setupHook = null;
        foreach (var held in Held) {
            if (held.State) Go(held.State, held.IsFirst);
        }

        Held.Clear();
        Watched.Clear();
    }

    private static void OnSetup(Action<BlackThreadState, bool> orig, BlackThreadState self, bool isFirst) {
        if (_going || !Due(self) || !(SaveDataMapping.Instance.BlackThreadRolls?.Contains(KeyOf(self)) ?? false) ||
            !_connected()) {
            orig(self, isFirst);
            return;
        }

        if (!Act(orig, self, isFirst, 0f)) {
            Logger.Info($"(coop) Black Thread roll held for the scene host's: {KeyOf(self)}");
            Held.Add((self, isFirst, Time.unscaledTime));
        }
    }

    /// <summary>Whether this setup reads or makes a roll (the game's own test in SetupThreaded: not forced).</summary>
    private static bool Due(BlackThreadState self) =>
        WorldRef(self) && !ThreadedRef(self) && SingRef(self) && !ForceRef(self) && !WillRef(self) &&
        !BlackThreadCore.IsAnyActive && SceneData.instance != null;

    private static PersistentItemKey KeyOf(BlackThreadState self) =>
        new() { Id = KeyName(self.gameObject.name) + "_BlackThread", SceneName = self.gameObject.scene.name };

    /// <summary>The step for a due setup; false when it holds.</summary>
    private static bool Act(Action<BlackThreadState, bool>? orig, BlackThreadState self, bool isFirst, float heldFor) {
        var key = KeyOf(self);
        var own = self.gameObject.name + "_BlackThread";
        var bools = SceneData.instance.PersistentBools;
        var saved = bools.TryGetValue(key.SceneName, key.Id, out var roll);
        var step = Of(saved, _roleKnown(), _sceneHost(), heldFor);
        if (step == Step.Hold) return false;

        if (step != Step.Alone && own != key.Id) {
            // a copy reads its original's roll: its own key gets the shared value, or none, so it rolls fresh as host
            if (saved) {
                bools.SetValue(new PersistentItemData<bool> { SceneName = key.SceneName, ID = own, Value = roll.Value, IsSemiPersistent = true });
            } else {
                bools.Remove(key.SceneName, own);
            }
        }

        if (orig != null) orig(self, isFirst);
        else Go(self, isFirst);

        if (step == Step.Alone) {
            if (Shares()) Logger.Info($"(coop) Black Thread roll: none came in {heldFor:0.0} s, {key} rolled here");
            return true;
        }

        if (step == Step.Roll && own != key.Id && bools.TryGetValue(key.SceneName, own, out var mine)) {
            bools.SetValue(new PersistentItemData<bool> { SceneName = key.SceneName, ID = key.Id, Value = mine.Value, IsSemiPersistent = true });
        }

        bool? now = bools.TryGetValue(key.SceneName, key.Id, out var after) ? after.Value : null;
        var unsent = Watched.TryGetValue(key, out var watched) && watched == null;
        Watched[key] = WatchedAt(step == Step.Roll, unsent, now); // a roll goes out at the next watch
        Logger.Info($"(coop) Black Thread roll {(step == Step.Roll ? "made as scene host" : "read")}: {key} = {now}" +
                    (heldFor > 0f ? $", after {heldFor:0.00} s held" : ""));
        return true;
    }

    private static void Go(BlackThreadState self, bool isFirst) {
        _going = true;
        try {
            Setup?.Invoke(self, [isFirst]);
        } finally {
            _going = false;
        }
    }

    /// <summary>Each update: held setups whose roll came (or whose game became the scene host, or that waited
    /// <see cref="HoldSeconds"/>) go on; the scene host sends its rooms' changed rolls.</summary>
    public static void OnUpdate() {
        for (var i = Held.Count - 1; i >= 0; i--) {
            var (state, isFirst, since) = Held[i];
            if (!state || !_connected() || SceneData.instance == null) {
                Held.RemoveAt(i);
                if (state) Go(state, isFirst);
                continue;
            }

            if (Act(null, state, isFirst, Time.unscaledTime - since)) Held.RemoveAt(i);
        }

        if (Watched.Count == 0 || Time.unscaledTime < _nextWatch || SceneData.instance == null) return;
        _nextWatch = Time.unscaledTime + WatchSeconds;
        foreach (var key in new List<PersistentItemKey>(Watched.Keys)) {
            if (!SceneManager.GetSceneByName(key.SceneName).isLoaded) {
                Watched.Remove(key);
                continue;
            }

            bool? now = SceneData.instance.PersistentBools.TryGetValue(key.SceneName, key.Id, out var item) ? item.Value : null;
            if (now == Watched[key]) continue;
            Watched[key] = now;
            if (now is not { } value || !Shares() || !_connected() || !_sceneHost() ||
                !SaveDataMapping.Instance.PersistentBoolIndices.TryGetValue(key, out var index)) continue;
            Logger.Info($"(coop) Black Thread roll shared: {key} = {value}");
            _send(index, SemiPersistence.Encode((byte) (value ? 1 : 0), SemiPersistence.AsAlone()));
        }
    }
}
