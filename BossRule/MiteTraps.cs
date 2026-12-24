using System;
using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7 hits) A waiting Mite Trap (Greymoor_16, the Mist's maze) springs on whoever its own trigger count takes in, and
/// only the game running the room runs its Control, whose count never takes in another player's copy: that player walked
/// through it unharmed (probe_trap_walk, NOTES 2437). When a trap's count in a game that only follows it takes in that
/// game's own hero, this says whether to tell the room, and whether a told trap springs. Unity-free, so BossRule.Tests
/// compiles it.
/// </summary>
internal static class MiteTraps {
    /// <summary>The state the trap waits in, and the event its own count sends it there.</summary>
    public const string Waits = "Idle", Event = "SPRING";

    private const string Sets = "/Trap Sets/";

    /// <summary>How far a told place may be from the trap it names: a waiting trap hangs still, and the closest two in a
    /// room are several units apart.</summary>
    private const float Near = 1f;

    /// <summary>Whether an object is a Mite Trap, by its name (its copy's too).</summary>
    public static bool IsTrap(string name) => name.StartsWith("Mite Trap", StringComparison.Ordinal);

    /// <summary>Whether this game tells the room its hero is in the trap: only a game whose trap does not run (the one
    /// that runs it counts its own hero), and not for a hero dead, dying on a hazard, respawning or between rooms.</summary>
    public static bool Tells(bool runs, bool dead, bool hazardDeath, bool respawning, bool transitioning) =>
        !runs && !dead && !hazardDeath && !respawning && !transitioning;

    /// <summary>Whether a told trap springs here: it runs here, still waits, and is the one of that path at the told
    /// place (Dust_Maze_04 has two of one path, and the maze's sets hang traps close together).</summary>
    public static bool Springs(bool runs, string? state, bool samePath, float dx, float dy) =>
        runs && state == Waits && samePath && Close(dx, dy);

    /// <summary>What a hold does next.</summary>
    public enum Hold { Holds, Releases, Breaks }

    /// <summary>(0.7.1 looks, S20) The trap's own times: from the step into it to its look for a hero (Antic), and from
    /// the grab to the release (Snap Hero's 0.1 s, then Hero End's 0.5 s).</summary>
    private const float AnticS = 0.15f, HoldS = 0.6f;

    /// <summary>The snap puts the trap's trigger away, so the count drops a hero just as the snap shows.</summary>
    private const float JustOutS = 0.1f;

    /// <summary>Whether a copied snap holds this game's hero, as the trap holds its own game's: still in its count, or
    /// under the snap (touched) after a stay the trap alone would have caught; the snap comes later here by the lag, and a
    /// hero it no longer touches is never pulled back.</summary>
    public static bool Catches(bool inside, float stayed, float sinceOut, bool touched) =>
        inside || (touched && (stayed >= AnticS || sinceOut <= JustOutS));

    /// <summary>What becomes of a hold that old. Broken, the hero is let go with no second bite: the trap gone, the hero
    /// dead or leaving the room.</summary>
    public static Hold Next(float age, bool trapGone, bool down, bool leaving) =>
        trapGone || down || leaving ? Hold.Breaks : age >= HoldS ? Hold.Releases : Hold.Holds;

    /// <summary>A trap's path as every game has it: the maze's controller moves its own picks out of Trap Sets to the
    /// scene's root, and a game that follows the layout leaves them in, so the part from Trap Sets down (probe_maze_trap:
    /// Dust_Maze_08's and Dust_Maze_03's picked traps did not spring by their whole path).</summary>
    public static string Shared(string path) =>
        path.IndexOf(Sets, StringComparison.Ordinal) is var at and >= 0 ? path.Substring(at + Sets.Length) : path;

    /// <summary>Whether two places are one trap's.</summary>
    public static bool Close(float dx, float dy) => dx * dx + dy * dy <= Near * Near;

    /// <summary>A trap's place and path as the room's word.</summary>
    public static string Text(float x, float y, string path) =>
        x.ToString("R", CultureInfo.InvariantCulture) + "|" + y.ToString("R", CultureInfo.InvariantCulture) + "|" + path;

    /// <summary>The place and path a word tells, or null.</summary>
    public static (float X, float Y, string Path)? Parse(string text) =>
        text.Split(['|'], 3) is [var a, var b, var path] &&
        float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
        float.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            ? (x, y, path)
            : null;
}
