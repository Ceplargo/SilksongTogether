using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.5 enemies B) Entity kinds whose stable scene id is hashed from the names and sibling places of their
/// hierarchy only, not their local places: the First Sinner's pins (3) to (7) rest where physics leaves them, 0.05
/// units apart in the two games, so a hash of places gave each game other ids and their copies never followed.
/// </summary>
internal static class NamedIds {
    /// <summary>Whether this kind's id comes from names and sibling places. Not inlined: the twin skips it (false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Hashes(EntityType type) => type == EntityType.FirstSinnerPin;
}
