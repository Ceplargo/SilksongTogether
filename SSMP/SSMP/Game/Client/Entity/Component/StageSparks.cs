using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 looks; NOTES 3052) The sparks behind Trobbio's fireworks (Flare Glitter/Pt Ambient, 580 of them for 3 s)
/// start on the scene host's word. The stage's own FSM plays them as he flashes, from its Idle alone, and comes back to
/// Idle after random waits of its own, 3.25 to 3.75 s: a second flash 3.48 s after the first found the host's ready and
/// the friend's still waiting, and the friend's game had no sparks (2026-12-20_125418-pair2). The object is followed
/// already (ThrownComponent.StageFollowed); whether its system emits is now one of its parts. Unity-free, so it is
/// tested without the game.
/// </summary>
internal static class StageSparks {
    private const string Stage = "Flare Glitter";

    /// <summary>Whether a followed object's particle system is one of its parts.</summary>
    public static bool Carries(string name, string? parent) => name == "Pt Ambient" && parent == Stage && FollowsHost();

    /// <summary>Whether an action of a stage's own FSM (StagePicks) plays the sparks: held where the host's word does.</summary>
    public static bool Holds(string picker, string action) =>
        picker == Stage && action == "PlayParticleEmitter" && FollowsHost();

    /// <summary>Whether the sparks start now: the host's emit, and its word before had them still.</summary>
    public static bool Starts(bool before, bool host) => host && !before;

    /// <summary>The switch bomb_arming+sparks skips (a skipped bool method returns false): each game's own FSM plays them
    /// again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsHost() => true;
}
