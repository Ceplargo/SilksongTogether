using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6) An enemy's health set by the game's own setup after its entity was made: a Black Thread World enemy's
/// BlackThreadState.SetupThreaded multiplies its health (customHPMultiplier 4: Bone_18's threaded Pilgrims, 20 to 80) as
/// it starts, which can come after SSMP's HealthManagerComponent took its health. In a game whose copy follows the scene
/// host's, that rise was a heal to put back, and the copy stayed at 20 against the host's 80 (0.6 enemies A, the
/// --black-thread Bone_18 rows; "controlled rise put back: Pilgrim 03(Clone) 80 to 20"). Each game makes the same
/// setup, so its health is the start of both. Unity-free, so it is tested without the game.
/// </summary>
internal static class SetupHealth {
    /// <summary>
    /// The component's last health after the game's setup moved its health from before to after. Only the active side's
    /// (the copy of a controlled entity, else the original) is the component's: Bone_18's hidden originals are set up
    /// about 70 ms before their copies (20 to 80), and taken as the copies' last health that read as a drop of
    /// the copies from 80 to 20, which was sent, and (0.7 sounds A, <see cref="TakeoverHealth"/>) lowered the originals.
    /// </summary>
    public static int Start(int lastHp, int before, int after, bool active) =>
        after != before && active && TakesSetupHealth() ? after : lastHp;

    /// <summary>
    /// (coop, 0.6 enemies A, 6c A) Whether a game puts its own threaded setup's change back: an entity that already holds
    /// a health from another game (an update received since it was made) holds the health after that game's setup, so
    /// its own setup, running late, would multiply it a second time. Shellwood_01's Pilgrim Fisher Enemy BT: a copy made
    /// again on re-entry at the host's 95 went to 332 (3.5 times), and the friend's game, made scene host between rows,
    /// took the room's 90 and made it 315; the host's stayed 95 and 90.
    /// </summary>
    public static bool KeepsHost(bool hostHealthSeen) => hostHealthSeen && KeepsHostOverSetup();

    /// <summary>Not inlined: the 6c A twin skips it, which gives false (a late setup multiplies the host's health).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsHostOverSetup() => true;

    /// <summary>Not inlined: black_threaded's twin skips it, which gives false (the setup's rise put back, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesSetupHealth() => true;
}
