using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.5 enemies A) An enemy's place sent again after it stops, as <see cref="StillResend"/> sends the hero's.
/// Entity sends the place only when it changes, as update data nothing resends, so a lost last update left a still
/// enemy shown off on the other screen until it moved: the Phantom placed for her plunge, then still 1.4 s, was shown
/// 18 to 23 units up in the friend's game through her landing, her blast on her there (dragoon_blast under lag, 3 of
/// about 110 plunges, each with the update's packet dropped; still_enemy forces it).
/// </summary>
internal static class PlaceResend {
    /// <summary>
    /// Milliseconds after the enemy's last move at which its unchanged place goes again.
    /// </summary>
    public static readonly long[] AfterMs = [100, 300];

    /// <summary>
    /// Whether the unchanged place is due to go again, sinceMoveMs after the enemy's last move, with sent resends gone
    /// already since that move (counted up here). Before a first move sent, sent starts at AfterMs.Length: nothing.
    /// </summary>
    public static bool Due(long sinceMoveMs, ref int sent) {
        if (!Resends() || sent >= AfterMs.Length || sinceMoveMs < AfterMs[sent]) {
            return false;
        }

        sent++;
        return true;
    }

    /// <summary>
    /// The switch (CoopQA skip; still_enemy's twin): false sends nothing again, as before.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Resends() => true;
}
