using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (0.7.2) The Swamp Muckmen calling in the distance (Swamp Muckman Caller Audio, in four swamp rooms): a sound object
/// that follows this game's own hero and picks a call or a splash at random. Its name and its "Control" FSM match the
/// Swamp Muckman's entry, so the registry took it for an enemy: the player who came in second had a copy that never
/// called (the pick of its clip isn't sent). Each game keeps its own instead, as with the scent piles (ScentPiles).
/// </summary>
internal static class FarCalls {
    /// <summary>Whether an object of this name is one (a numbered copy in the room too).</summary>
    public static bool IsCaller(string name) =>
        name.StartsWith("Swamp Muckman Caller Audio", StringComparison.Ordinal);

    /// <summary>The fix's switch (scent_piles+calls skips it: registered again, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Excludes() => true;
}
