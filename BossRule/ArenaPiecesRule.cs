using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (coop, 0.7.1; NOTES 3208) The pieces of an ordinary arena that an enemy breaks (Under_10's floor, Ant_08's wall and
/// platform), for a player who comes in after. SSMP passes the break itself on (CopiedSounds.RoomBreakEvents), but only to
/// the games in the room then: the late one's floor stayed whole while the fight went on. Unity-free, so it is tested
/// without the game.
/// </summary>
internal static class ArenaPiecesRule {
    /// <summary>A follow message's state that names a broken piece: "Arena Piece: ", then its path under the arena.</summary>
    public const string Prefix = "Arena Piece: ";

    /// <summary>The state each piece waits in while it is whole.</summary>
    public const string Whole = "State 1";

    /// <summary>A piece: its path under its BattleScene, its FSM, and the state in which it gives way.</summary>
    public readonly record struct Piece(string Path, string Fsm, string Gone) {
        /// <summary>Whether it has given way, not while it still shakes. on: its object is switched on (Under_10's floor goes
        /// off once it fell).</summary>
        public bool Broken(bool on, string? state) => !on || state == Gone;
    }

    private static readonly Dictionary<string, Piece[]> Rooms = new() {
        ["Under_10"] = [new Piece("Battle Active/Battle Floor", "Break", "Break")],
        ["Ant_08"] = [
            new Piece("Wall Chunk A", "Wall Chunk Break", "State 2"),
            new Piece("Wall Chunk - Plat", "Wall Chunk Break", "State 2")
        ]
    };

    private static readonly Dictionary<string, Piece[]> StartRooms = new() {
        // walls its hunters come out from behind (Battle Scene/BattleStart Inspect Region, Wave 1 Start: BREAK to each)
        ["Ant_08"] = [
            new Piece("Wall Chunk B", "Wall Chunk Break", "State 2"),
            new Piece("Wall Chunk C", "Wall Chunk Break", "State 2")
        ]
    };

    /// <summary>(0.7.2) An arena's start script that also acts on the room itself: its path under its BattleScene, its FSM,
    /// the state it waits in and the one that acts as the fight starts.</summary>
    public readonly record struct Script(string Path, string Fsm, string Waits, string Starts);

    /// <summary>The start script to run in the games it did not run in, or null.</summary>
    public static Script? StartScript(string room) =>
        room == "Ant_08" ? new Script("BattleStart Inspect Region", "Control", "Idle", "Wave 1 Start") : null;

    public static Piece[] Of(string room) => Rooms.TryGetValue(room, out var pieces) ? pieces : [];

    /// <summary>The pieces the arena's own start breaks: each game breaks its own as its arena starts, whoever started it
    /// (the starter's script has broken that game's before).</summary>
    public static Piece[] AtStart(string room) => StartRooms.TryGetValue(room, out var pieces) ? pieces : [];
}
