using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3) A Bell Goomba has no corpse of its own until its FSM's "Normal" state gives it one (SetPropertyV2 on its
/// death effects' CorpsePrefab). A copy never runs that state, nor does an original a takeover puts straight into the last
/// scene host's state, so it died with no corpse in the other game (NOTES 1083, 3804). Both now take it as they start
/// (EntityInitializer.InitializeFsm runs on both). Unity-free, so it is tested without the game.
/// </summary>
internal static class OwnCorpse {
    /// <summary>Whether a state's set of a property is one that gives the enemy its corpse.</summary>
    internal static bool Takes(string state, string? property) =>
        state == "Normal" && property == "CorpsePrefab" && Copies();

    /// <summary>Not inlined: a --skip of it gives false (no corpse, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Copies() => true;
}
