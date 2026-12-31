using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.4, NOTES 4152) A copy that first learns the scene host's state takes that state's box switches
/// (SetCollider). A copy follows each switch as it happens, so one made after the switch kept the box as its own game's
/// enemy, live for a few frames as the room loaded, had it: on or off by chance. The Song Automaton Shield's guard is on
/// for as long as it faces the hero (its script "Shield Collider"), and a player who came in while it did could hit
/// through the raised shield, until its next turn. Unity-free, so it is tested without the game.
/// </summary>
internal static class LateBoxes {
    /// <summary>Whether a copy takes the box switches of the state it learns: its first (the later ones' come with their
    /// own replays), and no entity's own body, whose colliders ColliderComponent keeps.</summary>
    public static bool Takes(bool learnedBefore, bool isEntity) => !learnedBefore && !isEntity;

    /// <summary>Whether a late copy takes them. Not inlined: the check's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
