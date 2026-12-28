using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.3) The spark and clang of a needle on a Bay Pirate Cannon's ball in flight (TinkEffect) show in every game.
/// Each game's own copy of the slash and of the ball had to meet, and a ball a little off its original was passed by: of
/// 124 such clangs in Pirates' rows of 2026-12-25, 9 showed in the scene host's game alone and 4 in the other alone (Block
/// Hit v2). Now each game sends its ball's clang (PropHits, a PropHit of kind 6), and one whose own ball has not rung shows
/// it. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class StruckClangs {
    /// <summary>One strike's clangs in one game lie at most this far apart in time: its own and another's word.</summary>
    public const float Same = 0.35f;

    /// <summary>Whether another game's word is still to be shown, the ball's own clang here this long ago.</summary>
    public static bool Shows(float sinceOwn) => sinceOwn >= Same;

    /// <summary>Whether the ball's own clang stays unseen, another's word shown this long ago.</summary>
    public static bool Mutes(float sinceShown) => sinceShown < Same;

    /// <summary>The switch the twin skips (a skipped bool method returns false): each game rings its own alone.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
