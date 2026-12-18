using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed stage copy's part that its own FSM switched off while the scene host's update in
/// hand still shows it on stays off until the host's word turns off too, for at most OwnBounce.MaxHold (the named rows'
/// copies alone, Named: no other followed copy was run with it). The follow sets each
/// part as the host's last word says after the copy's own FSM has run, so the Fourth Chorus's lava rocks, which blow
/// up in their own FSM in every game (Explosion on, then off), had their Explosion switched on again by the follow in
/// the frame their own FSM switched it off: the host's off came 17 to 60 ms later, and each switch-on played the
/// explosion's shake and splash again (8 of the friend's 19 Explosion starts, Bone_East_08, rocks probe 2). Unity-free,
/// so SSMP.Tests tests it.
/// </summary>
internal static class OwnOff {
    /// <summary>(Hits, NOTES 2386) The copies the two holds were shown to need, by object name prefix: the Fourth
    /// Chorus's lava rocks (SongGolemRocks), stage copies; (0.7 hits) the Dock Foremen's lava rocks, thrown by their
    /// Dock Flyers and the barrels' stage copies: a copy that blew by its own fuse after the host's 0.065 s blast had
    /// its Explosion switched off by the host's word in that frame and every frame after, so the friend's game showed
    /// no blast box (Dock_09 at lag 50, 2026-12-12_022145-sweep-pair2: the copy's own blast 0.138 s after the host's).
    /// A copy nobody ran with them follows the host's word at once: the Skull Tyrant's boulders fired their own LAND in
    /// the air and HoldsOn left their Impact Damager on there.</summary>
    private static readonly string[] Rows = ["SG Lava Rock", "DF Lava Rock"];

    /// <summary>(Hits, NOTES 2386) Whether this copy's parts get the two holds: a named row's.</summary>
    public static bool Named(string name) {
        foreach (var row in Rows) {
            if (name.StartsWith(row, System.StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>Whether the copy's own code switched the part off since the follow left it on, the host's word still on.
    /// </summary>
    public static bool TurnedOff(bool leftOn, bool nowOn, bool hostOn) => leftOn && !nowOn && hostOn && Keeps();

    /// <summary>Whether the follow leaves it off: its own off within MaxHold and the host's word still on.</summary>
    public static bool Holds(float offAt, float now, bool hostOn) =>
        hostOn && now - offAt >= 0f && now - offAt <= OwnBounce.MaxHold && Keeps();

    /// <summary>(OwnOn) Whether the copy's own code switched the part on since the follow left it off, the host's word
    /// still off: its own start came before the host's (the friend's rock blew first).</summary>
    public static bool TurnedOn(bool leftOn, bool nowOn, bool hostOn) => !leftOn && nowOn && !hostOn && Keeps();

    /// <summary>(OwnOn) Whether the follow leaves it on: its own start within MaxHold and the host's word still off.
    /// </summary>
    public static bool HoldsOn(float onAt, float now, bool hostOn) =>
        !hostOn && now - onAt >= 0f && now - onAt <= OwnBounce.MaxHold && Keeps();

    /// <summary>The switch a twin skips: the follow switches the part on again at once.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Keeps() => true;
}
