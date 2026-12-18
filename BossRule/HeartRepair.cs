using System;

namespace BossRule;

/// <summary>
/// (0.7 sounds B, NOTES 2154) A save that lost a Silk Heart before 0.7: the first game back from the memory set the
/// shared win flag while its own +1 was skipped as the leader's, and the leader's never came. At load the host's game
/// gives back silkRegenMax up to the count of the hearts' win flags it holds; never lowers it. Only flags set after the
/// heart in the game alone, whose boss scene then never loads again: the Bell Beast's (Bone_05's Battle End End, from
/// Silk Heart Memory Return; her boss scene loads only while it is false) and the Ward boss's (NOTES 2166: Ward_02's
/// Battle End on HEART COLLECTED; Ward_02_boss loads only while WillLoadWardBoss, which needs it false) and Lace's
/// tower's (the game-alone run, NOTES 2105: not set by her corpse's talk, which ends with the heart out and the flag
/// false; set with silkRegenMax's +1 as the hero comes back from Memory_Silk_Heart_LaceTower; her Boss Scene is held by
/// it). Unity-free for the tests.
/// </summary>
internal static class HeartRepair {
    public static readonly string[] Flags = { "defeatedBellBeast", "wardBossDefeated", "defeatedLaceTower" };

    /// <summary>(0.7 sounds B, NOTES 2109) Each of those hearts' memory and its flag: the flag is set inside the
    /// memory, just before the heart's add (the Fourth Chorus's comes at its death, before its memory: not here).</summary>
    public static readonly (string Memory, string Flag)[] Memories = {
        ("Memory_Silk_Heart_BellBeast", "defeatedBellBeast"), ("Memory_Silk_Heart_WardBoss", "wardBossDefeated"),
        ("Memory_Silk_Heart_LaceTower", "defeatedLaceTower")
    };

    /// <summary>Whether scene is one of Memories and its flag is set (read as a game comes into the scene).</summary>
    public static bool Had(string scene, Func<string, bool> flag) {
        foreach (var (memory, name) in Memories) {
            if (memory == scene) return flag(name);
        }

        return false;
    }

    /// <summary>How many to give back: up to flagsSet, none at or above it.</summary>
    public static int ToRepair(int silkRegenMax, int flagsSet) => Math.Max(0, flagsSet - silkRegenMax);
}
