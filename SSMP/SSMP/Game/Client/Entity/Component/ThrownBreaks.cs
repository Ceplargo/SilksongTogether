using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6 enemies A, Task 4) A thrown object that breaks on a player breaks in every game. The other games' copy of
/// what the scene host's enemy threw runs its own FSM too, so a copy that touched its game's own player (its hero box, its
/// swing) broke there while the scene host's flew on: the Lightbearer's globe for up to 1 s, still able to hurt the
/// scene host's player (NOTES 951; an item of 2026-10-26). The copy's
/// game sends the state its copy left and the one it went to; the scene host's object, if it is still in the left one,
/// goes there too, and its next update carries that to every game. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class ThrownBreaks {
    /// <summary>A copy's game: whether its copy's change of state on a touch is sent to the scene host: the touch was
    /// this game's own player and the copy is one the scene host follows.</summary>
    public static bool Sends(bool changed, bool ownPlayer, bool followed) => changed && ownPlayer && followed && Shares();

    /// <summary>The scene host: whether its object goes to the sent state: its FSM is still in the state the copy left,
    /// and the sent one is another of that FSM's states.</summary>
    public static bool Applies(byte current, byte from, byte to, int stateCount) => current == from && to != from && to < stateCount && Shares();

    /// <summary>(0.7.4) A copy's game: whether the scene host's word switches a copy's part on (<paramref name="hostOn"/>).
    /// Not the hurt box of one that broke here on this game's own player (<paramref name="broke"/>): that word is from
    /// before the break, and the thing could hurt again after it was gone. Off it goes as ever, and the pool's next throw is
    /// a new copy.</summary>
    public static bool GivesOn(bool hostOn, bool isOn, bool hurtBox, bool broke) =>
        hostOn && (isOn || !hurtBox || !broke);

    /// <summary>The switch a twin skips: each game's copy breaks on its own again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
