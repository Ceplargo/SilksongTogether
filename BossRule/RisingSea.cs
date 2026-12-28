using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.3) Bay_Treasure_Island's storm sea and the water that fills the sinking galleon (Bay_Ship_05): one sea for the
/// room. The scene host's game moves it, as fast as the game itself would for the player furthest behind; it starts in
/// every game with the first player who sets it off, and a player it catches stops it, puts it back to its bottom and
/// starts it again in every game. The rules here; the game side in <see cref="SeaFollow"/>.
/// </summary>
internal static class RisingSea {
    public const string Prefix = "Sea:";

    /// <summary>A room's sea, by its own Control: its bottom after a catch, its top, the state it rises in after one, and its
    /// units a second for a player at (x, y) with the sea at seaY.</summary>
    public sealed record Sea(string Scene, float BottomY, float TopY, string RiseState, Func<float, float, float, float> SpeedFor);

    // 1; 4.5 up the left side; 10 from the top's camera area
    public static readonly Sea Storm = new("Bay_Treasure_Island", 19f, 48.61f, "Rise",
        (x, y, _) => y >= 55.4f && x is >= 276f and <= 307f ? 10f : x < 293f && y > 35f ? 4.5f : 1f);

    // 1 until the player is over the first climb; then 2.5, or 5 while it is more than 15 behind them
    public static readonly Sea Galleon = new("Bay_Ship_05", 44.96f, 97.4f, "Rise Slow", 
        (_, y, seaY) => y <= 59.5f ? 1f : y - seaY > 15f ? 5f : 2.5f);

    /// <summary>The room's sea, or null.</summary>
    public static Sea? Of(string? scene) => scene == Storm.Scene ? Storm : scene == Galleon.Scene ? Galleon : null;

    private const float EaseUnits = 3f;  // under the top, where it eases into it

    public const string Started = "start";
    public const string Stop = "stop";
    public const string Reset = "reset";
    public const string Rise = "rise";

    /// <summary>The sea's units a second: the game's own for each player, the slowest of them.</summary>
    public static float Speed(Sea sea, float seaY, IEnumerable<(float X, float Y)> players) =>
        players.Select(p => sea.SpeedFor(p.X, p.Y, seaY)).DefaultIfEmpty(1f).Min();

    public static float Step(Sea sea, float y, float speed, float seconds) =>
        Math.Min(sea.TopY, y + (y >= sea.TopY - EaseUnits ? Math.Max(speed, 3f) : speed) * seconds);

    /// <summary>What a game tells the room as its own sea's Control goes from one state to another, or "".</summary>
    public static string Told(string from, string to) => to switch {
        "Hazard Stop" => Stop,
        "Reset Pos" => Reset,
        "Rise" or "Rise Slow" when from == "Restart Pause" => Rise,
        _ => ""
    };

    /// <summary>The scene host's word: whether the sea rises, its height and its speed.</summary>
    public static string At(bool rising, float y, float speed) =>
        string.Format(CultureInfo.InvariantCulture, "at|{0}|{1:R}|{2:R}", rising ? 1 : 0, y, speed);

    public static bool TryParse(string word, out bool rising, out float y, out float speed) {
        y = speed = 0f;
        var parts = word.Split('|');
        rising = parts.Length == 4 && parts[1] == "1";
        return parts.Length == 4 && parts[0] == "at"
               && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
               && float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out speed);
    }

    /// <summary>Whether a hero is under the sea, past its reach (its water is a band 1.4 below its place to 3.3 above):
    /// the way up is through it, and the camera follows the sea.</summary>
    public static bool Under(float heroY, float seaY) => heroY < seaY - 3f;

    /// <summary>Whether a hazard respawn place lies under the storm's sea at its bottom.</summary>
    public static bool Drowned(float markerY) => markerY < Storm.BottomY + 4.5f;

    /// <summary>Whether a sea stopped this long goes on by itself: the caught player died or left.</summary>
    public static bool GoesOn(float stoppedS) => stoppedS > 10f;
}
