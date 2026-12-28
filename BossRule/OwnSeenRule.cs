using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Game;

namespace BossRule;

/// <summary>
/// (0.7.3) Where a story scene decides whether to play, and whether this game's player still has to see it (OwnScenes):
/// only those reads get "not yet" in place of the shared value. Every other reader (doors, quests, enemies, talks) gets
/// the shared one. Not in Act 3: the Last Judge's gate plays nothing there and would stay shut. Unity-free for the tests.
/// </summary>
internal static class OwnSeenRule {
    /// <summary>An FSM that reads a scene's value: its room, its object, the value, and the room's door behind the scene
    /// (whoever comes in there finds the way open, as the shared value has it).</summary>
    private static readonly (string Room, string Owner, string Value, string? Behind)[] Fsms = {
        ("Coral_Judge_Arena", "Boss Scene", "SeenLastJudgeGateOpen", "right1"),
        ("Coral_Judge_Arena", "Boss Scene", "visitedCitadel", null)
    };

    private const string BayOpening = "bayIntroSequenceCompleted";

    /// <summary>The scenes a room loads (SceneAdditiveLoadConditional) while a value is not set.</summary>
    private static readonly Dictionary<string, string> Loaded = new() {
        ["City_Lace_cutscene"] = "visitedCitadel",
        // only until the Widow is beaten (the loader's other test), so its quest, begun again, is never one already done
        ["Belltown_cutscene"] = "SeenBelltownCutscene"
    };

    /// <summary>Whether an FSM's read of a value gets "not yet".</summary>
    public static bool HidesFromFsm(IReadOnlyCollection<string>? own, string room, string owner, string value,
        string entry, bool act3) =>
        !act3 && Fsms.Any(f => f.Value == value && f.Owner == owner && f.Room == room && f.Behind != entry) &&
        OwnScenes.Unseen(own, value);

    /// <summary>The value a loader of this scene gets as "not yet", or null.</summary>
    public static string? HidesFromLoader(IReadOnlyCollection<string>? own, string? scene, bool act3) =>
        !act3 && scene != null && Loaded.TryGetValue(scene, out var value) && OwnScenes.Unseen(own, value) ? value : null;

    /// <summary>The value a room's switch (TestGameObjectActivator) gets as "not yet", or null: Bellhart's
    /// half for after the scene, whose small title came up as the film began, and the bay's chapel.</summary>
    public static string? HidesFromSwitch(IReadOnlyCollection<string>? own, string room, string owner, string entry, bool act3) =>
        (room, owner) switch {
            ("Belltown", "Cutscene States") => HidesFromLoader(own, "Belltown_cutscene", act3),
            // the bay's chapel: for whoever comes down to it, as up from the bay it would stand in the way; Act 3 too, as alone
            ("Bay_02", "Chapel States") when entry == "top1" && OwnScenes.Unseen(own, BayOpening) => BayOpening,
            _ => null
        };

    /// <summary>Whether this game's player has seen the scene that sets these values: another player's run of it is not
    /// followed.</summary>
    /// <param name="own">The player's own entries.</param>
    /// <param name="values">The values the scene sets (the catalog's).</param>
    /// <param name="set">Whether a shared value is set.</param>
    public static bool Saw(IReadOnlyCollection<string>? own, IEnumerable<string> values, Func<string, bool> set) =>
        values.Any(v => OwnScenes.IsScene(v) && set(v) && !OwnScenes.Unseen(own, v));
}
