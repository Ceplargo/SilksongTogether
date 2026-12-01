using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.5 enemies A) A game's SendEventByNameV3 sends its event only when its active bool is true on entry, so the
/// scene host's sends it on to the other games' copies only then. The Swamp Shaman's Summon state sends TRAP to
/// Shadow_18's swinging spike trap through one, gated by "Summon Trap": SSMP copied the plain SendEventByName (his Trap
/// state's) but not this, so after a Summon the trap swung in the scene host's game alone (probe_swing_trap under lag,
/// NOTES 729). Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class GatedEvents {
    /// <summary>Whether a SendEventByNameV3 sent its event, from its active bool on entry (the game's OnEnter).</summary>
    internal static bool Sends(bool active, bool none) => active && !none && CopiesGated();

    /// <summary>Not inlined: its check's twin skips it, which gives false (no gated event goes to the other games).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CopiesGated() => true;
}
