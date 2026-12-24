using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.5 enemies B) Which of an enemy's root colliders its copy keeps in step with the scene host's (ColliderComponent).
/// The Peaks Drifter has two BoxCollider2Ds on its root, the hurt box and the box that hurts heroes, and its Die turns both
/// off for the 2.5 s it is away; sent the first only, the friend's copy kept the second on where it died, and it hurt the
/// friend there (PEAK's E2, probe_drifter_respawn). Unity-free, so it is tested without the game.
/// </summary>
internal static class RootColliders {
    /// <summary>How many of the root's <paramref name="count"/> colliders are kept in step: every one, or (the twin, as
    /// before 0.5) the first only.</summary>
    internal static int Kept(int count) => SyncsAll() ? count : System.Math.Min(count, 1);

    /// <summary>Whether the colliders' states differ from those last sent (none sent yet: they do).</summary>
    internal static bool Changed(bool[]? last, bool[] now) {
        if (last == null || last.Length != now.Length) return true;
        for (var i = 0; i < now.Length; i++) {
            if (last[i] != now[i]) return true;
        }

        return false;
    }

    /// <summary>Not inlined: its check's twin skips it, which gives false (the first collider only).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SyncsAll() => true;
}
