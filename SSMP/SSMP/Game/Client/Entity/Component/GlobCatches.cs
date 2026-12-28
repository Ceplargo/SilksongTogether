using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3, NOTES 3794) A followed glob of the Huge Gull's or a large gull's that has caught this game's hero is its
/// own from then on. It holds the hero (no control, not drawn) for 1.1 s, and only its own Release Hero gives the hero
/// back. The follow switched the glob's Hero Detector on again as the scene host's is, so it caught the same hero twice,
/// which bursts a glob without Release Hero: the hero stayed held and unseen for good. The host's Burst, given straight,
/// would leave Release Hero out too. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class GlobCatches {
    /// <summary>The FSM and its bool that is true from the catch to Release Hero.</summary>
    public const string Fsm = "Control", Caught = "Hero Caught";

    /// <summary>Whether a copy of this name can catch a hero.</summary>
    public static bool Catches(string name) => name.StartsWith("Bay Gull Glob", StringComparison.Ordinal);

    /// <summary>Whether a copy is followed no more: it holds this game's hero.</summary>
    public static bool IsOwn(bool caught) => caught && LetsGo();

    /// <summary>What a ThrownBreak names in place of an FSM: the copy caught that game's hero.</summary>
    public const byte Took = byte.MaxValue;

    /// <summary>(NOTES 3798) Whether the other games' own glob of that number goes: it is used up where it holds a hero, and
    /// flew on empty in the others, where it could catch the second player too.</summary>
    public static bool GoesElsewhere(bool caught) => caught && Shares();

    /// <summary>(NOTES 3808) Whether a copy whose number the scene host's update no longer names is left alone: it holds this
    /// game's hero. The host's word comes in the frame of the catch when one glob catches both players: put on the list of copies
    /// let go, the next word of the same end switched it off with the hero in it, unseen and without control for good.</summary>
    public static bool EndsByItself(bool caught) => caught && KeepsHeld();

    /// <summary>The switch a twin skips: it goes on that list too, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsHeld() => true;

    /// <summary>The switch a twin skips: it flies on in the other games, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>The switch a twin skips: a glob that holds the hero is followed on, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LetsGo() => true;
}
