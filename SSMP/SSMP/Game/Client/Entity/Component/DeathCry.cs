using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) A dead enemy's corpse cries out in one clip of a table's, picked at random (ActiveCorpse.PlayVoice), so the
/// two players heard two different cries. Both games now pick by where the corpse was thrown from, which the death's message
/// carries already. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class DeathCry {
    /// <summary>The number both games pick a corpse's cry number `cry` by (its first as it falls, the next as it lands): the
    /// place and speed the scene host's game threw it with, bit for bit as its message carries them.</summary>
    internal static int Pick(float x, float y, float speedX, float speedY, int cry) {
        unchecked {
            var pick = 17;
            foreach (var part in new[] { x, y, speedX, speedY }) pick = pick * 31 + part.GetHashCode();
            return pick * 31 + cry;
        }
    }

    /// <summary>Not inlined: a check's twin skips it, which gives false (each game picks its own cry, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Shares() => true;

    /// <summary>Pick's number for the pieces a corpse breaks into (CorpseChunker, CorpseRegular, FlingChildrenOnStart), which no cry has: both games throw them
    /// alike. A dead Clam Air's shell fell into the sea in one game and onto a rock in the other, so one splash or none
    /// showed (Bay_Island_Clam, 2026-12-26_020841).</summary>
    internal const int Pieces = -1;

    /// <summary>Not inlined: a check's twin skips it, which gives false (each game throws its own pieces, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SharesPieces() => true;
}
