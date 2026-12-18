using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 looks, C10 step 2b) A singer's thread effect: EnemySingControl's OnEnter spawns Effects'
/// SilkPossesionObjSing at the singer (its overlay sound hornet_silk_sprint_overlay with it), unless the action has no
/// thread effects or a forced sing holds the singer; without a puppet string, or in the Black Thread world, the
/// NoPuppet one. The copy's sing replay played the sing alone, so the friend's game showed no threads on Lace or the
/// Moss Mothers. Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class SingThreads {
    /// <summary>Whether the copy's sing shows the threads, as the game's OnEnter.</summary>
    internal static bool Shows(bool noThreadEffects, bool inForcedSing) =>
        !noThreadEffects && !inForcedSing && ShowsOnCopies();

    /// <summary>Whether the threads are the puppet-string ones (SilkPossesionObjSing) or SilkPossesionObjSingNoPuppet.</summary>
    internal static bool Puppet(bool noPuppetString, bool blackThreadWorld) => !noPuppetString && !blackThreadWorld;

    /// <summary>Not inlined: sing_threads' twin skips it, which gives false: the copy's sing shows no threads.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool ShowsOnCopies() => true;
}
