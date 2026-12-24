namespace BossRule;

/// <summary>What another game's end of Lace's corpse's talk does in this game (LaceHeart).</summary>
internal enum LaceStep {
    /// <summary>Nothing: her heart is out or had, or this game's own talk is about to bring it out.</summary>
    None,
    /// <summary>Her heart comes out; her corpse here has no talk to end (none arrived, or its talk is over).</summary>
    Heart,
    /// <summary>Her heart comes out and her corpse, not talked to here, dies as it died there.</summary>
    Dies,
    /// <summary>This game's player is in her talk: it ends now, and its own end brings the heart out.</summary>
    EndTalk
}

/// <summary>
/// (0.7.1 World, S34; known differences, NOTES 2900) Lace's Silk Heart (Song_Tower_01) comes out at the end of her
/// corpse's talk (its NPC's Control, End: SILK HEART APPEAR), so in the talker's game only. Unity-free for the tests.
/// </summary>
internal static class LaceHeartRule {
    /// <summary>The win a room's heart sets, for the rooms where it comes out in one game alone: Lace's, and the Ward
    /// boss's (Ward_02: his Boss Scene's Silk Heart state, which runs only in the scene host's game). Else null.</summary>
    public static string? Win(string? room) => room switch {
        "Song_Tower_01" => "defeatedLaceTower",
        "Ward_02" => "wardBossDefeated",
        _ => null
    };

    /// <summary>The Ward boss back in his room as the player whose connection was lost is in the memory again: whether he
    /// goes, by his Boss Scene's state (null with none here). Nobody has started him in Idle; never in a fight.</summary>
    public static bool BossGoes(string? arena, bool heartOut) => arena == "Idle" && !heartOut;

    /// <param name="heartOut">Whether her heart is out in this game.</param>
    /// <param name="had">Whether the save has the win (set with the heart's reward).</param>
    /// <param name="talk">Her corpse's talk's state here, or null with no corpse out here (the Ward boss leaves none).</param>
    public static LaceStep Step(bool heartOut, bool had, string? talk) =>
        heartOut || had ? LaceStep.None
        : talk switch {
            null => LaceStep.Heart,
            "Idle" => LaceStep.Dies,
            "End Pause" or "Death" or "Death 2" or "End" => LaceStep.None,
            _ => LaceStep.EndTalk
        };
}
