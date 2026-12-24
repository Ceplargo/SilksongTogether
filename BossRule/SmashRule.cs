using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7 looks) The pure part of SmashFollow: the Last Judge room's gate posts (SmashableTile) each broke on a roll of
/// its own game's (smashChance 0.303) at each touch of a Tile Smasher, with a random broken sprite and tilt, so a post
/// broke in one game only and its rocks (activateOnSmash) showed there alone (page s, page v's stump).
/// </summary>
internal static class SmashRule {
    /// <summary>Whether a post's own touch is passed by: in a game that follows the scene host, any body's but this
    /// game's own hero's, and never the scene host's break applied here.</summary>
    public static bool Skips(bool follows, bool echoing, bool byOwnHero) => follows && !echoing && !byOwnHero;

    /// <summary>Whether a touch's break goes to the room: it broke the post here, in a game that does not follow.
    /// </summary>
    public static bool Sends(bool follows, bool before, bool after) => !follows && !before && after;

    /// <summary>(0.7.1) The seed a tile draws its broken sprite and tilt with, from its path (FNV-1a): the same in every
    /// game, and on every load of the room.</summary>
    public static int Seed(string path) {
        unchecked {
            var hash = 2166136261u;
            foreach (var c in path) hash = (hash ^ c) * 16777619u;
            return (int) hash;
        }
    }

    /// <summary>(0.7.1 world, NOTES 3231) The seed a breakable's flung pieces draw by (BreakDraws): its room and path, the same in
    /// every game. Most rooms use the same barrel names, so by the path alone the same few rolls came up everywhere.
    /// "fire": without a word, one room of three barrels still threw no rock (PieceSeedTests counts them).</summary>
    public static int PieceSeed(string room, string path) => Seed("fire " + room + "/" + path);

    /// <summary>A break as sent: the broken sprite's index, the post's tilt after (degrees), its path.</summary>
    public static string Text(string path, int sprite, float angle) =>
        sprite.ToString(CultureInfo.InvariantCulture) + "|" + angle.ToString("R", CultureInfo.InvariantCulture) + "|" + path;

    /// <summary>A sent break, or null.</summary>
    public static (string Path, int Sprite, float Angle)? Parse(string text) {
        var parts = text.Split(['|'], 3);
        if (parts.Length != 3 || parts[2].Length == 0 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sprite) ||
            !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var angle)) return null;
        return (parts[2], sprite, angle);
    }
}
