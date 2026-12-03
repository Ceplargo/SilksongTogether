namespace BossRule;

/// <summary>
/// (0.5.1 Enemies B, Task 8) Room objects that read a boss's facing by name. In a game that is not its room's scene host
/// SSMP shows a copy of each enemy ("Coral King(Clone)") and turns that copy with the scene host's updates; the room's own
/// object stays hidden and stands where its copy is, but never turns. Memory_Coral_Tower's Air Spear (Control, Attack)
/// copies "Coral King"'s x scale as it is sent AIR SPEAR, so in the friend's game it read the hidden king's first facing
/// every time and dove from the other side (the final build's three Coral King rows: 6 of 13 dives; probe_air_spear: the
/// hidden king faced -1 from start to end); the Uppercut Spear picks its side by his x scale the same way. The hidden one
/// now takes its copy's x facing as such a reader reads it
/// (<see cref="CopyFacing"/>). Unity-free, so it is tested without the game.
/// </summary>
internal static class CopyFacings {
    // (the reading FSM's object, its FSM, the object it reads)
    private static readonly (string Reader, string Fsm, string Read)[] Reads = [
        ("Air Spear", "Control", "Coral King"),
        // its Dir sends itself L or R by his x scale (SendEventByScale), then stands at the hero: the rows' UC Antic, its
        // box 10.2 units to the other side of the hero in the friend's game
        ("Uppercut Spear", "Control", "Coral King"),
    ];

    /// <summary>Whether this FSM's read of that object's scale takes the object's copy's facing first.</summary>
    public static bool Takes(string reader, string fsm, string read) =>
        System.Array.IndexOf(Reads, (reader, fsm, read)) >= 0;

    /// <summary>The hidden object's new local x scale: its own size, turned when its world facing is not its copy's.
    /// </summary>
    public static float LocalX(float localX, float worldX, float copyWorldX) =>
        copyWorldX == 0 || worldX == 0 || worldX > 0 == copyWorldX > 0 ? localX : -localX;
}
