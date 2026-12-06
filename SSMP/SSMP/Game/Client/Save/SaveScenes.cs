namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.6 world A) Which scene's saved objects a room's save watch takes: the room's own, and each scene loaded beside
/// it as a part of it (RoomParts: a loader's boss or caravan scene). Aqueduct_05's caravan troupe lives in
/// Aqueduct_05_caravan, which Caravan_States loads beside the room; the watch took the active scene's objects only, so a
/// talk's saved value (Caravan Troupe Leader Fleatopia NPC) was never sent and the other game kept its own (NOTES 1203).
/// Unity-free.
/// </summary>
internal static class SaveScenes {
    /// <summary>
    /// Whether a saved object in the scene named is watched with the room: the room itself, or a part of it (moveTarget:
    /// the room a scene move under way goes to, or null).
    /// </summary>
    public static bool Watched(string objectScene, string room, string? moveTarget) =>
        objectScene == room || (WatchesRoomParts() && Entity.RoomParts.IsPart(objectScene, room, moveTarget));

    /// <summary>
    /// Whether a part's saved objects are watched. Not inlined: additive_saves' twin switches it off with a patch (it
    /// then reads false), and the watch takes the active scene's objects only again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool WatchesRoomParts() => true;
}
