using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using SSMP.Game.Client.Save;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Random = UnityEngine.Random;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>(coop, 0.7 looks) The hooks on a Rubble Field's boulder spawns (SilkRubble.cs).</summary>
internal static partial class SilkRubble {
    /// <summary>The wave's own Wait, 0 as its state starts; it runs after the spawns, so a frame behind them.</summary>
    private static readonly AccessTools.FieldRef<Wait, float> Waited = AccessTools.FieldRefAccess<Wait, float>("timer");

    /// <summary>The scene host's seeds.</summary>
    private static readonly System.Random Draws = new();

    /// <summary>
    /// A boulder the pool made new for a seeded spawn, and its seed: its FSM's first start comes a frame later
    /// (PlayMakerFSM.Start), outside the spawn, and draws on the same seed as a reused boulder's restart inside it.
    /// </summary>
    private static readonly Dictionary<int, int> Fresh = new();

    private static Hook? _updateHook;
    private static Hook? _startHook;

    /// <summary>Hook the spawns; a hook that fails (a game update renamed it) is logged and each game draws its own.</summary>
    public static void Register() {
        try {
            _updateHook ??= new Hook(
                typeof(SpawnObjectFromGlobalPoolOverTimeV2).GetMethod(nameof(SpawnObjectFromGlobalPoolOverTimeV2.OnUpdate))!,
                Update
            );
            _startHook ??= new Hook(
                typeof(PlayMakerFSM).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance)!, Start
            );
        } catch (Exception e) {
            Logger.Error($"Could not hook the Rubble Fields' spawns, each game drops its own boulders:\n{e}");
        }
    }

    /// <summary>Take the hooks off.</summary>
    public static void Deregister() {
        _updateHook?.Dispose();
        _startHook?.Dispose();
        _updateHook = _startHook = null;
        Clear();
        Fresh.Clear();
    }

    /// <summary>
    /// The scene host's game sends its event to this object: a field's attack gets a new seed, sent with the event (0
    /// for any other object).
    /// </summary>
    public static int Sent(GameObject? target) {
        if (target == null || !IsField(target.transform.parent?.name, target.name)) {
            return 0;
        }

        var seed = Draws.Next();
        Take(target.GetInstanceID(), seed);
        return seed;
    }

    /// <summary>A copied event reaches this object with the scene host's seed.</summary>
    public static void Received(GameObject? target, int seed) {
        if (target != null && IsField(target.transform.parent?.name, target.name)) {
            Take(target.GetInstanceID(), seed);
        }
    }

    /// <summary>
    /// A field's spawn with a seed: the game's own OnUpdate (SpawnObjectFromGlobalPoolOverTimeV2), its draws seeded, its time by Due.
    /// The boulder's FSM draws its sprite, depth, flip and whether it meets the ledges (Init, Collider?) when it
    /// starts: inside the spawn for a reused boulder, a frame later for a new one; both on the spawn's seed. Its
    /// offsets and scale come after, on a seed of their own, so neither changes how many draws the other takes.
    /// </summary>
    private static void Update(Action<SpawnObjectFromGlobalPoolOverTimeV2> orig, SpawnObjectFromGlobalPoolOverTimeV2 self) {
        var owner = self.Owner;
        var action = owner == null ? -1 : Array.IndexOf(self.State.Actions, self);
        if (owner == null || SpawnSeed(owner.GetInstanceID(), action) is not { } seed ||
            Array.Find(self.State.Actions, a => a is Wait) is not Wait wait) {
            orig(self);
            return;
        }

        if (!Due(owner.GetInstanceID(), action, Waited(wait) + Time.deltaTime, self.frequency.Value, wait.time.Value)) {
            return;
        }

        if (self.gameObject.Value == null) {
            return;
        }

        var vector = Vector3.zero;
        var euler = Vector3.up;
        if (self.spawnPoint.Value != null) {
            vector = self.spawnPoint.Value.transform.position;
            if (!self.position.IsNone) {
                vector += self.position.Value;
            }

            euler = !self.rotation.IsNone ? self.rotation.Value : self.spawnPoint.Value.transform.eulerAngles;
        } else {
            if (!self.position.IsNone) {
                vector = self.position.Value;
            }

            if (!self.rotation.IsNone) {
                euler = self.rotation.Value;
            }
        }

        GameObject? spawned = null;
        FleaCampSeats.Seeded(seed, () => Random.state, s => Random.state = s, Random.InitState,
            () => spawned = self.gameObject.Value.Spawn(vector, Quaternion.Euler(euler)));
        Spawned(owner.GetInstanceID(), action);
        if (spawned == null) {
            return;
        }

        if (spawned.GetComponent<PlayMakerFSM>() is { Fsm.Started: false }) {
            Fresh[spawned.GetInstanceID()] = seed;
        }

        var boulder = spawned;
        FleaCampSeats.Seeded(Mix(seed, 1, 0), () => Random.state, s => Random.state = s, Random.InitState, () => {
            if (self.originVariationX != null) {
                boulder.transform.Translate(Random.Range(-self.originVariationX.Value, self.originVariationX.Value), 0f, 0f, Space.World);
            }

            if (self.originVariationY != null) {
                boulder.transform.Translate(0f, Random.Range(-self.originVariationY.Value, self.originVariationY.Value), 0f, Space.World);
            }

            if (self.scaleMin != null && self.scaleMax != null) {
                var scale = Random.Range(self.scaleMin.Value, self.scaleMax.Value);
                if (Mathf.Abs(scale - 1f) > 0.001f) {
                    boulder.transform.localScale = new Vector3(scale, scale, scale);
                }
            }
        });
        BlackThreadState.HandleDamagerSpawn(owner, spawned);
    }

    /// <summary>A new boulder's FSM starts on its spawn's seed; every other FSM starts as before.</summary>
    private static void Start(Action<PlayMakerFSM> orig, PlayMakerFSM self) {
        if (Fresh.Count == 0 || !Fresh.TryGetValue(self.gameObject.GetInstanceID(), out var seed)) {
            orig(self);
            return;
        }

        Fresh.Remove(self.gameObject.GetInstanceID());
        FleaCampSeats.Seeded(seed, () => Random.state, s => Random.state = s, Random.InitState, () => orig(self));
    }
}
