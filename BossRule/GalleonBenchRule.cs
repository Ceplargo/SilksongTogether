namespace BossRule;

/// <summary>
/// (0.7.3) The galleon's bench room (Bay_Ship_09) has one door, which the game walls up for good once the engine is
/// broken. Alone nobody is caught there: the engine's own script (Bay_break_engine, Wake) moves the respawn to its room's
/// escape marker. The broken engine is shared (destroyedBayGalleonEngine) and a respawn is each player's own, so a player
/// away from the engine kept the bench, and woke behind the wall at each death and each load. That player's respawn goes
/// where the breaker's went. The bench room's door leads where the breaker comes to next, out of the engine's room by its
/// right1: into that room by right1 a hero lands under its floor or behind its one-way walls.
/// </summary>
internal static class GalleonBenchRule {
    public const string Room = "Bay_Ship_09", Door = "right1";
    public const string EscapeRoom = "Bay_Ship_08", EscapeMarker = "Death Respawn Marker Escape";
    public const string OutRoom = "Bay_Ship_02", OutDoor = "left2";

    /// <summary>Whether a respawn, or a hero, in this room is behind the wall.</summary>
    public static bool ShutIn(bool engineBroken, string? room) => engineBroken && room == Room;
}
