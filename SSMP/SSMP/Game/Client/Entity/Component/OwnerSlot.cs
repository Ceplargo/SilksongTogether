using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B, NOTES 1577) A followed copy's FSM is given the scene host's state straight, so a fresh copy may
/// never run the states that store its owner (the Widow's bell: GetOwner into Self in Init and Fling Up). Its Self stays
/// empty, and an action on Self does nothing: the bell's impact (AudioPlayRandom on Self) played nowhere in the other
/// game, about one landing in five under lag (probe_harp_ring). When a copy is made, an empty Self is filled with the copy, as GetOwner would.
/// Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class OwnerSlot {
    /// <summary>Whether an FSM's GameObject variable of this name, empty or not, is filled with its owner.</summary>
    public static bool Fills(string name, bool empty) => empty && name == "Self" && FillsOwner();

    /// <summary>The switch a twin skips: an empty Self stays empty.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FillsOwner() => true;
}
