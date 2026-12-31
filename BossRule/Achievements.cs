using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.7.4) The game awards an achievement in the doer's game alone (a wish handed in, a toll paid, a boss's end), so the
/// other players had the thing and never its achievement; the game makes none up later (CheckAllAchievements is empty in
/// this version). Each award of a key named here goes out as a note (EarnedNote, on the talk notes' way), and every other
/// game in the session awards it by the game's own call, which drops one its player has. Nothing is read from the save, so
/// a join gives nothing. A key named in neither list stays its player's own, since Steam can't take one back:
/// SPEEDRUN_1, SPEED_COMPLETION, COMPLETION, STEEL_SOUL and STEEL_SOUL_FULL (each game reads its own in its ending),
/// ENDING_A, ENDING_C and ENDING_E (EndingRule plays those for everyone), and BELLHOME (the game gives it to each player
/// who walks into the finished house). The Unity side is in Achievements.Game.cs.
/// </summary>
internal static partial class Achievements {
    /// <summary>For things that are the group's in every save (SSMP's kind Shared).</summary>
    private static readonly HashSet<string> Group = [
        "FIRST_WISH", "GOURMAND_WISH", "PINSTRESS_WISH", "HERALD_WISH", "SHAKRA_FINAL_QUEST", "GARMOND_FINAL_QUEST",
        "EVA_FINAL_QUEST", "FLEAS_HALF", "FLEAS_ALL", "CITADEL_SONG", "WHITE_FLOWER_GAINED", "BELLWAYS_FULL", "BELLWAY_MELODY",
        "TUBES_FULL", "DEFEATED_BELLBEAST", "DEFEATED_LACE_1", "DEFEATED_SONG_GOLEM", "DEFEATED_WIDOW", "DEFEATED_LAST_JUDGE_1",
        "DEFEATED_COGWORK_DANCERS", "DEFEATED_TROBBIO", "DEFEATED_LACE_2", "DEFEATED_PHANTOM_1", "DEFEATED_FIRST_SINNER",
        "DEFEATED_CORAL_KING", "DEFEATED_FLOWER_QUEEN", "DEFEATED_HUNTER_QUEEN", "DEFEATED_GREEN_PRINCE", "BAY_DEFEAT_ANGEL",
        "BAY_GET_SUB", "BAY_GET_MEMENTO",
        "JOURNAL_HALF", "JOURNAL_FULL",  // Nuu's wish and memento: hers to give once in a save
        "ENDING_D",  // the Twisted Child's: no EndingRule for it
    ];

    /// <summary>For items and upgrades: the group's while item sharing is on, else each player's own (SSMP's kind Item).
    /// BAY_DEFEAT_BLUEBLOOD comes with the upgraded crest. The tools', skills' and crests' own are not here: one that arrives
    /// is unlocked by the game's own call, which awards them in each game already.</summary>
    private static readonly HashSet<string> Items = [
        "FIRST_MASK", "ALL_MASKS", "FIRST_SILK_SPOOL", "ALL_SILK_SPOOLS", "ALL_SILK_HEARTS", "ALL_MAPS", "BAY_DEFEAT_BLUEBLOOD",
    ];

    /// <summary>Whether a game's award of a key goes to every other player in the session too.</summary>
    public static bool ForEveryone(string key, bool itemSharing) => Group.Contains(key) || itemSharing && Items.Contains(key);
}
