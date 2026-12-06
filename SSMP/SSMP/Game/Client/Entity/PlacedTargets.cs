using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.6 enemies A) Whether a SetPosition2d's place goes to the copies. SSMP replayed none: Lost Lace's Control
/// puts Boss Control's Slam Tendrils under her (Slam: GetPosition2d of herself into Pos X, then SetPosition2d), and the
/// friend's copy left them where they were, every damager of her ground slam up to 12.1 units from the host's (CS
/// Antic and Stomp Antic, 10 of 10 samples each; NOTES 1222). The scene host's game sends where the object ended up.
/// Not an entity (SSMP sends its place anyway), not the hero (each game's own), not an every-frame one (the copy has
/// no variables to follow it with; one place would freeze it). Unity-free, so it is tested without the game.
/// </summary>
internal static class PlacedTargets {
    /// <summary>Whether a SetPosition2d's place on this object is sent.</summary>
    public static bool Sends(bool everyFrame, bool isHero, bool inRegistry) =>
        !everyFrame && !isHero && !inRegistry && SendsPlaces2d();

    /// <summary>Not inlined: the Lost Lace row's twin skips it, which gives false (no place sent, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsPlaces2d() => true;
}
