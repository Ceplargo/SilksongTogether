using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.1) Marks another player's thrown tool shown in this game, and everything it spawns that could hurt an
/// enemy (the Sting Shard's spines, the Pimpillo's blast). Copies come from a prefab of their own, so from a pool of
/// their own: a copy made harmless is never thrown again as this player's own tool.
/// </summary>
internal class RemoteToolCopy : MonoBehaviour {
    private static readonly List<RemoteToolCopy> Live = [];
    private static readonly Dictionary<GameObject, GameObject> Prefabs = new();
    private static Transform? _holder;

    /// <summary>While a copy is made or run: whether its thrower wears the Pollip Pouch, for the tools' own tint.</summary>
    public static bool? PouchAs { get; private set; }

    /// <summary>The player it was thrown by and the tool's name; null on what a copy spawned, which ends by itself.</summary>
    public GameObject? Thrower { get; private set; }

    private string? Tool { get; set; }

    private bool Poisoned { get; set; }

    private bool Ended { get; set; }

    /// <summary>The copy an object belongs to, or null.</summary>
    public static RemoteToolCopy? Of(Object? source) {
        if (Live.Count == 0) return null;
        var obj = source switch { Component c => c ? c.gameObject : null, GameObject g => g, _ => null };
        return obj ? obj!.GetComponentInParent<RemoteToolCopy>(true) : null;
    }

    /// <summary>The prefab another player's copies of a tool, or of what it spawns, are made from.</summary>
    public static GameObject PrefabFor(GameObject original) {
        if (original.GetComponent<RemoteToolCopy>()) return original;
        if (Prefabs.TryGetValue(original, out var made) && made) return made;

        if (!_holder) {
            var holder = new GameObject("SSMP Tool Copies");
            holder.SetActive(false); // nothing under it wakes up
            DontDestroyOnLoad(holder);
            _holder = holder.transform;
        }

        made = Instantiate(original, _holder);
        made.name = $"{original.name} SSMP Copy";
        made.AddComponent<RemoteToolCopy>();
        return Prefabs[original] = made;
    }

    /// <summary>Throws a copy as its game's pool would, tinted by its thrower's pouch.</summary>
    public static GameObject Throw(GameObject original, Vector3 position, GameObject thrower, string tool, bool poisoned) {
        GameObject thrown = null!;
        WithPouch(poisoned, () => thrown = PrefabFor(original).Spawn(position));
        var copy = thrown.GetComponent<RemoteToolCopy>();
        (copy.Thrower, copy.Tool) = (thrower, tool);
        return thrown;
    }

    /// <summary>Runs a copy's own code with its thrower's pouch, not this player's.</summary>
    public void AsThrower(Action run) => WithPouch(PouchAs ?? Poisoned, run);

    /// <summary>Runs a copy's start-up with its thrower's pouch, not this player's.</summary>
    internal static void WithPouch(bool poisoned, Action run) {
        var before = PouchAs;
        PouchAs = poisoned;
        try {
            run();
        } finally {
            PouchAs = before;
        }
    }

    /// <summary>How many copies of a thrower's tool are out here.</summary>
    public static int Count(GameObject thrower, string tool) =>
        Live.Count(c => c.Thrower == thrower && c.Tool == tool && !c.Ended);

    private Vector3? _liesAt;

    /// <summary>(0.7.2) A copy of a tool that lies there already: a Sting Shard's first 0.15 s are a throw's, in which one
    /// put down where it lies fell 0.86 units and stuck there; it sticks at once instead (Update).</summary>
    public static void Lie(GameObject copy, Vector3 at) {
        if (copy.TryGetComponent<RemoteToolCopy>(out var mark)) mark._liesAt = at;
    }

    /// <summary>Puts a copy before the others: its tool was thrown before theirs (KeepNewest ends the oldest).</summary>
    public static void AsOldest(GameObject copy) {
        if (!copy.TryGetComponent<RemoteToolCopy>(out var mark) || !Live.Remove(mark)) return;
        Live.Insert(0, mark);
    }

    /// <summary>
    /// The thrower has this many of a tool left out: the oldest copies over that break (none stays for good), and the
    /// oldest of the rest smoke, as many as the thrower's Cogflies do.
    /// </summary>
    public static void KeepNewest(GameObject thrower, string tool, int left, int smoking) {
        var copies = Live.Where(c => c.Thrower == thrower && c.Tool == tool && !c.Ended).ToList();
        var over = Mathf.Max(copies.Count - left, 0);
        foreach (var copy in copies.Take(over)) {
            copy.Ended = true;
            if (copy.TryGetComponent<ToolItemLimiter>(out var limiter)) limiter.BreakInternal();
        }

        foreach (var copy in copies.Skip(over).Take(smoking)) {
            if (!copy.TryGetComponent<ClockworkHatchling>(out var fly) || fly.damagedAudioLoop.isPlaying) continue;
            fly.damagedParticles.Play();
            fly.damagedAudioLoop.Play();
        }
    }

    /// <summary>What a Cogfly asks of its sprite as it bursts: to hide it at the end (ClockworkHatchling.HitLanded).</summary>
    private static readonly AccessTools.FieldRef<tk2dSpriteAnimator, tk2dSpriteAnimator.AnimationCompletedDelegate?> AtEnd =
        AccessTools.FieldRefAccess<tk2dSpriteAnimator, tk2dSpriteAnimator.AnimationCompletedDelegate?>("AnimationCompletedEvent");

    /// <summary>(0.7.2) Whether a copy starts without what its last burst left: put away mid-burst (its thrower left the
    /// room), a Cogfly kept that wish, and the next one from the pool hid at the end of its first animation.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool StartsClean() => true;

    private void OnEnable() {
        if (StartsClean() && TryGetComponent<ClockworkHatchling>(out var fly) && fly.animator) AtEnd(fly.animator) = null;
        (Thrower, Tool, Ended, _liesAt) = (null, null, false, null);
        Poisoned = PouchAs ?? false;
        Live.Add(this);
        BaseAttackTool.FixRemoteTool(gameObject);
    }

    private void OnDisable() => Live.Remove(this);

    /// <summary>The thrower left the room or the game, or this player did: in the thrower's game it is gone too.</summary>
    private void Update() {
        if (Tool != null && !(Thrower && Thrower!.activeInHierarchy)) {
            gameObject.Recycle();
            return;
        }

        if (_liesAt is not { } at || !TryGetComponent<PlayMakerFSM>(out var fsm) || fsm.ActiveStateName != "Fly") return;
        _liesAt = null;
        transform.position = at;
        fsm.SendEvent("TERRAIN");
    }
}
