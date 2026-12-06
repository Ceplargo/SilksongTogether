namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6 enemies A) A Wisp Flame Lantern's break, shared with the lantern as an entity (LanternAims). Each lantern
/// saves its break (its PersistentBoolItem), and SSMP's save sync sent it to the other games, where it broke that game's
/// own lantern. As an entity, the other games show a copy, whose item saved under its own name ("Wisp Flame
/// Lantern(Clone)"), which no save data lists: the friend's break never left its game. And a break arriving there went to
/// the hidden original (probe_wisp_lanterns, 2026-12-05). Now the copy saves under its lantern's id, and a break arriving
/// for a copy breaks its lamp with the game's own Breakable.BreakSelf (its FSM is off). Unity-free, so it is tested
/// without the game.
/// </summary>
internal static class LanternBreaks {
    /// <summary>Whether an entity's copy saves under its lantern's id (by the scene host's object's name).</summary>
    public static bool KeepsId(string hostName) => hostName.StartsWith("Wisp Flame Lantern") && Shares();

    /// <summary>Whether an arriving break breaks this saved object's lamp itself: a lantern's copy.</summary>
    public static bool BreaksCopy(string name) =>
        name.StartsWith("Wisp Flame Lantern") && name.EndsWith("(Clone)") && Shares();

    /// <summary>The switch the twin skips (a skipped bool method returns false): a copy's break stays in its game.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
