using System;
using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.7.1 World, K4; known differences, NOTES 1225 and 2900) Verdania's lily pads that bite: Clover_04b's two Lilypad
/// Trap Setters each make one of three pads bite (its Control's Is Enemy), at random in each game, so a pad safe on one
/// screen bit on the other. The scene host's biting pads are taken by the other games
/// (LilyTrapFollow). The other rooms' traps agree already and are left alone: Clover_02c's is an SSMP entity,
/// Clover_10's and Clover_10_web's setters switch on a Set, and Clover_03's pad never bites (its random draw never starts). Unity-free for the tests.
/// </summary>
internal static class LilyTraps {
    public const string Prefix = "LilyTrap:";
    /// <summary>A following game's ask for the scene host's biting pads.</summary>
    public const string Ask = "?";

    public static readonly string[] Rooms = ["Clover_04b"];

    /// <summary>The biting pads' paths as a room word (after Prefix); none of them: "".</summary>
    public static string Word(IEnumerable<string> biting) => string.Join("|", biting);

    /// <summary>A word's biting pads, or null for an ask.</summary>
    public static HashSet<string>? Parse(string word) =>
        word == Ask ? null : new HashSet<string>(word.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Whether a pad in this state can be switched now: it floats or waits, with no body on it, not biting and
    /// not coming back.</summary>
    public static bool Clear(string state) =>
        state is "Inactive" or "Restart" or "Set Idle Pos" or "Drift L" or "Drift R" or "Bop L" or "Bop R" or "Wall L" or "Wall R";
}
