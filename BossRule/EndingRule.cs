namespace BossRule;

/// <summary>
/// (0.5.1 world B) Grand Mother Silk's ending, chosen in one game, plays in every game: a game whose player is elsewhere
/// (not in her room, where the cutscene follow plays it) played on, its world now Act 3's by the shared values, while
/// the chooser's game played the ending (probe_snare_fight, run 2026-12-01_161434-pair4: the friend sat in Cradle_02).
/// The chooser's game sends its Death Sequence's last state before her ending's scene change (To End Cinematic A or C);
/// the server sends that state to every player, and a game in another room does what the state does: the ending's
/// achievement and menu style, the ending marked complete, the change to its cinematic, and for the Snared Silk ending
/// the black thread world. Unity-free, so it is tested without the game.
/// </summary>
internal static class EndingRule {
    /// <summary>What a game elsewhere plays: the cinematic's scene, the achievement and menu style key, the ending's
    /// SaveSlotCompletionIcons.CompletionState name, and whether the black thread world starts.</summary>
    public sealed record Ending(string Scene, string Key, string Kind, bool BlackThread);

    /// <summary>The ending a Death Sequence state starts in a game elsewhere, or null.</summary>
    public static Ending? Elsewhere(string state) => state switch {
        "To End Cinematic C" => new Ending("Cinematic_Ending_C", "ENDING_C", "Act2SoulSnare", true),
        "To End Cinematic A" => new Ending("Cinematic_Ending_A", "ENDING_A", "Act2Regular", false),
        _ => null
    };

    /// <summary>Whether a game in <paramref name="here"/> plays the ending another game's state in
    /// <paramref name="from"/> starts: not in her room (the follow plays it there), and not already in the ending's
    /// cinematic (its own To End Cinematic took it there before the other game's state came).</summary>
    public static bool Plays(string? here, string from, Ending ending) =>
        here != null && here != from && here != ending.Scene;

    /// <summary>Whether the server sends this cutscene state to every player, not only to its room's.</summary>
    public static bool ToEveryone(string state) => Elsewhere(state) != null;
}
