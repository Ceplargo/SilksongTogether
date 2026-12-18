using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A stage copy its own FSM bounced keeps its own motion until the scene host's update in hand
/// rises too. The other games' copy of a followed stage object runs its own FSM and is put each frame where the scene
/// host's last update, carried on by its speed, says. The Bell Beast's AtkBells bounce in their own FSM (Bounce: set
/// to the ground, speed up 14, the bell impact sound), but the host's update in hand was from before the host's own
/// bounce, so the copy was put back below the ground the next frame, landed again and played the sound again: 3 or 4
/// impacts a bounce, the bell 0.4 units into the floor for 3 frames (2026-12-07_125723-sweep, Burst Antic). Unity-free,
/// so SSMP.Tests tests it.
/// </summary>
internal static class OwnBounce {
    /// <summary>The longest the follow waits for the host's update to rise: a few send intervals.</summary>
    public const float MaxHold = 0.25f;

    /// <summary>Whether the copy's own FSM turned its fall up since the follow last set its speed.</summary>
    public static bool Turned(float setY, float nowY) => setY < 0f && nowY > 0f && Follows();

    /// <summary>Whether the follow waits: the copy bounced within MaxHold and the host's update in hand still falls.
    /// </summary>
    public static bool Holds(float bouncedAt, float now, float hostY) =>
        now - bouncedAt >= 0f && now - bouncedAt <= MaxHold && hostY < 0f && Follows();

    /// <summary>The switch a twin skips: the follow puts the copy where the host's update says at once again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
