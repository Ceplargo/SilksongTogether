using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7.3) Where Sea of Sorrow's two talkers who move about stand (<see cref="NpcPlaces"/>): the tavern's bartender walks to
/// and fro and the mansion's attendant stands in front or rummages behind, each game's own by its own draws. Now the game
/// that runs the room leads and the others follow. Unity-free, so it is tested without the game.
/// </summary>
internal static class NpcPlaceRule {
    private const float Near = 0.25f;  // units: no step for less (a walk's end is told about 0.1 off)

    /// <summary>The state a following bartender goes to from this one, or null: way, the way the leading game's walks (-1 left,
    /// 1 right, 0 not); x, their place here; told, their place there.</summary>
    public static string? Step(string state, int way, float x, float told) => state switch {
        "Idle" when way != 0 => way < 0 ? "Move L" : "Move R",
        "Idle" when told < x - Near => "Move L",
        "Idle" when told > x + Near => "Move R",
        "Move L" when way > 0 || way == 0 && x <= told => "Move L End",
        "Move R" when way < 0 || way == 0 && x >= told => "Move R End",
        _ => null
    };

    public static int Way(string state) => state switch { "Move L" => -1, "Move R" => 1, _ => 0 };

    /// <summary>Whether this state of the bartender's script is a talk with this game's player.</summary>
    public static bool Talks(string state) => state is not ("Init" or "Check Gull" or "Idle" or "Move Dir" or "Move L" or "Move L End"
        or "Move R" or "Move R End" or "Startle" or "Sing" or "Sing End" or "");

    public static string Tell(string where, float x) => $"{where}|{x.ToString("0.####", CultureInfo.InvariantCulture)}";

    public static (string Where, float X)? Read(string word) =>
        word.Split('|') is [var where, var x] && float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var at)
            ? (where, at) : null;
}
