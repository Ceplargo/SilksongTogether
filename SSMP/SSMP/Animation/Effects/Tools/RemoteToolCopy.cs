using System;
using System.Collections.Generic;
using System.Linq;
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

    private void OnEnable() {
        (Thrower, Tool, Ended) = (null, null, false);
        Poisoned = PouchAs ?? false;
        Live.Add(this);
        BaseAttackTool.FixRemoteTool(gameObject);
    }

    private void OnDisable() => Live.Remove(this);

    /// <summary>The thrower left the room or the game, or this player did: in the thrower's game it is gone too.</summary>
    private void Update() {
        if (Tool != null && !(Thrower && Thrower!.activeInHierarchy)) gameObject.Recycle();
    }
}
