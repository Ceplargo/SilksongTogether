using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) A blue enemy that heals itself (LifebloodState: some health back 0.75 s after a hit, with a glow and a
/// sound). A copy ran that on its own clock too: where the scene host's heal came first the copy was whole and showed no
/// glow, where its own came first it showed one health the host's game did not have. Now a copy heals only as the scene
/// host's enemy does, and shows it then. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class BlueHeal {
    /// <summary>Whether this game's enemy heals by its own clock: not a copy (copy) of another game's.</summary>
    internal static bool HealsAlone(bool copy) => !copy || !Follows();

    /// <summary>Whether a health change from the scene host's game is such a heal (healAmount: the most one gives back).</summary>
    internal static bool Shows(int change, int healAmount) => change > 0 && change <= healAmount && Follows();

    /// <summary>Whether the scene host tells of its enemy's heal as it comes (health before and after its own healing), ahead
    /// of the frame's poll: a hit that landed before that poll made the two one loss, and the copy showed no glow.</summary>
    internal static bool TellsNow(int before, int after) => after > before && Ahead();

    /// <summary>Not inlined: the twin blue_heals+hit skips it, which gives false (the heal waits for the poll).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Ahead() => true;

    /// <summary>Not inlined: a check's twin skips it, which gives false (each copy heals by its own clock, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Follows() => true;
}
