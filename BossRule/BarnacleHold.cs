using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.4) A Swamp Barnacle's hold of a player who goes down in it: by its own last bite, or before that by something
/// else, such as frost. It was looked at for its last bite alone, so on its thread it went on: it took the body into its
/// mouth, chewed it, and stood in its killing bite for good (NOTES 3744). Unity-free.
/// </summary>
internal static class BarnacleHold {
    /// <summary>Its killing bite, which has no way on. No other enemy of the game has a step of this name.</summary>
    public const string Kills = "Kill Hornet";

    /// <summary>The step of its own by which it lets go, from the step it holds a hero in; null: it holds none.</summary>
    public static string? Release(string? state) => state switch {
        Kills => "Throw Hero",
        _ when !EndsEarly() => null,
        "Grab Start" or "Capture Hero" or "Open Maw" or "Suck Start" or "Check Weight" or "Suck Up" or "Struggle" => "Escape",
        "Grab" or "Muffle Music?" or "Chew Start" or "Chewing" or "Chew Damage" or "Do Struggle" => "Unmuffle Music?",
        "Unmuffle Music? 2" => "Throw Hero",
        _ => null
    };

    [MethodImpl(MethodImplOptions.NoInlining)]  // revive's twin +thread skips it
    public static bool EndsEarly() => true;
}
