namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits) The source of another player's landed hit replayed in the scene host's game
/// (HealthManagerComponent.PlayMissedHits): the nearest other player, else a stand-in. The game's Hit and TakeDamage read
/// the source unguarded (hitInstance.Source.GetComponent&lt;DamageEnemies&gt;()), so a replay with none, its hitter gone
/// from the room as the hit came, threw inside the reliable entity update ("(coop) hit: Mitefly (2)(Clone) from none",
/// then a NullReferenceException), and the rest of that update was lost. Leaving the hit out would lose its stun, flash
/// and sound; its health and death come with the other game's health change either way. Unity-free.
/// </summary>
internal static class MissedHitSource {
    /// <summary>The nearest other player, or the stand-in when there is none.</summary>
    public static T Of<T>(T? nearest, System.Func<T> standIn) where T : class =>
        nearest ?? (StandsIn() ? standIn() : null!);

    /// <summary>Not inlined: missed_gone's twin skips it, which gives false (no stand-in: the hit has no source, as
    /// before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool StandsIn() => true;
}
