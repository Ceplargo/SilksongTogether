using System;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.4) When a pod on the Blue Whale's vines bursts. Its vine counts it down (TimedActivator, 3.75 s, then a sizzle of
/// 0.75 s) on each game's own clock, which stops for a moment when that game's player is hit, so the same pod burst up to
/// 0.4 s apart on the two screens. The scene host's game tells the others as a pod starts to sizzle, and theirs sizzles
/// from that moment on; its own is left alone. The rules here; the game side in <see cref="PodFollow"/>. Unity-free.
/// </summary>
internal static class VinePods {
    public const string Prefix = "Pod:";
    public const string Room = "Bay_Island_Basement", Script = "Break Control", Active = "Active", Sizzle = "Sizzle";
    private const string Parent = "Lifeblood Vines Parent";

    public enum Does { Nothing, Starts, StartsAgain }

    /// <summary>What this game's pod does on the word, from its state and how long it has sizzled (s).
    /// shortcut: a pod over 0.75 s ahead has burst before the word comes; the most seen in play is 0.42 s (NOTES 3940). Past
    /// that, hold it at the end of its sizzle till the word.</summary>
    public static Does On(string? state, float ran) =>
        state == Active ? Does.Starts : state == Sizzle && ran > 0f ? Does.StartsAgain : Does.Nothing;

    /// <summary>A pod's name in every game: its path from the vine's parent on, which leaves its folder to grow.</summary>
    public static string? Name(string path) =>
        path.IndexOf(Parent, StringComparison.Ordinal) is >= 0 and var at ? path.Substring(at) : null;

    /// <summary>The switch the twin skips: each game's pods on its own clock, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Together() => true;
}
