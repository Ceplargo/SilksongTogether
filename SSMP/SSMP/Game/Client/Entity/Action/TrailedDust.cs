using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.1 looks; NOTES 3053) Trobbio's jump dust (Pt JumpDust) comes by the way he moves, 7 specks a unit, for
/// 0.3 s from the jump's start. A copy of him is shown about 0.5 units behind its jump (PredictiveInterpolation eases
/// it to each place sent), so its window closed before the last of the way: 38 specks for the host's 44. A copy's window
/// stays open for that much longer; it leaves the same dust along the same way. Set on the copy's own effect alone: a
/// takeover goes on with the room's original. Unity-free, so it is tested without the game.
/// shortcut: one time for every connection. At 0.035 s the copy's dust was 0.97 of the host's without lag and 0.95 at
/// 50 ms, so 0.05 and 0.06 s would be even; on a much slower one take the smoother's correction time.
/// </summary>
internal static class TrailedDust {
    private const float Own = 0.3f, Trails = 0.055f;

    /// <summary>How long a copy's effect emits, or null where it is left as the game made it.</summary>
    public static float? Lasts(string effect, string body) =>
        effect == "Pt JumpDust" && body is "Trobbio(Clone)" or "Tormented Trobbio(Clone)" && KeepsUp() ? Own + Trails : null;

    /// <summary>Not inlined: the twin skips it (false): the copy's dust ends with the game's own window.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsUp() => true;
}
