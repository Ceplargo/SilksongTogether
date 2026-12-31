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

    /// <summary>Whether a film's own title comes up whatever area the player is in and has visited: a missed one's, and in a
    /// session Bellhart's always (0.7.4), the only one that waits for it for good. A first visitor who lost the connection
    /// between the title and the film's end comes back in Bellhart's area with the film not seen. The title is in the
    /// film's own scene, loaded only when the film plays, so no other player's title is touched.</summary>
    public static bool BringsTitle(IReadOnlyCollection<string>? own, string scene, Func<string, bool> set, bool act3,
        bool inSession) =>
        inSession && scene == "Belltown_cutscene" || HidesFromLoader(own, scene, act3) is { } value && set(value);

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

    private const string LaceHalls = "laceMeetCitadel", LaceSteps = "encounteredLaceBlastedBridge";

    /// <summary>(0.7.4) Whether a script's plain read of a value (GetPlayerDataBool) gets "not yet".</summary>
    public static bool HidesFromRead(IReadOnlyCollection<string>? own, string room, string owner, string value,
        Func<string, bool> set, bool act3) =>
        !act3 && value is LaceSteps or LaceHalls &&
        (room, owner) is ("Coral_19", "Encounter Scene Control") or ("Dust_01", "Lace Encounter Control") &&
        // missed, so it has been: its script also takes Lace out of the Deep Docks, which only a first meeting may do
        set(LaceSteps) && OwnScenes.Unseen(own, LaceSteps) && OwnScenes.Unseen(own, value);

    /// <summary>(0.7.4) The value an object that a value switches off gets as "not yet", or null.</summary>
    public static string? HidesFromObject(IReadOnlyCollection<string>? own, string room, string owner, string value, bool act3) =>
        !act3 && value == LaceHalls && (room, owner) is
            // her scene, and the title for after it, as her scene brings its own
            ("Song_05", "Lace Scene") or ("Song_20", "Lace Scene") or ("Song_20", "Area Title Controller") &&
        OwnScenes.Unseen(own, value) ? value : null;

    /// <summary>(0.7.4) Whether a script begins its quest: not Lace, met by one more player in the Citadel's halls, or
    /// Citadel Ascent, done since for everyone, would be back in the quest log as not done.</summary>
    public static bool BeginsQuest(string owner, Func<string, bool> set) => owner != "Lace NPC Citadel Meet" || !set(LaceHalls);

    /// <summary>(0.7.4) Whether a script that asks if a crest is unlocked gets "not yet": the scene that gives the hero
    /// back after the Pirate Captain's shrine. Each player closes the crest's message on their own, and the first one's
    /// scene unlocks the crest for all; a later one's switched itself off at that. The door it answers has taken the
    /// hero's control by then. By any other way in, a crest once unlocked still switches it off.</summary>
    public static bool HidesCrest(string room, string owner, string entry) =>
        (room, owner, entry) is ("Bay_Treasure_Island", "Crest Get Shrine Return", "door_memoryEnd");
}

/// <summary>
/// (0.7.4, NOTES 4129) Ballow's line from the gramophone in the diving bell's wreck: whoever comes down by the ride gets
/// the full one at their first talk, also when another player has been there (`visitedAbyss`) or has heard it (the wreck's
/// own saved value). Kept in this game's memory only: who rides again after a rejoin hears it once more. Unity-free.
/// </summary>
internal sealed class WreckLine {
    public const string Value = "visitedAbyss", Owner = "Wake Up Scene", Loop = "Ballow Broken loop";

    /// <summary>Whether the full line waits for this player, and the gramophone stands as at a first visit.</summary>
    public bool Due { get; private set; }

    /// <summary>The wreck's script reads whether the Abyss has been visited: as the room loads, and again as the ride's
    /// passenger wakes up.</summary>
    /// <param name="state">The state it reads in.</param>
    /// <param name="save">The save being played.</param>
    public void Read(string? state, object save) => Due = state == "Door Entry" && !ReferenceEquals(_heardIn, save);

    /// <summary>The script turns a yes or no into a text: at the talk, the line. A full one that waited is given now.</summary>
    /// <returns>Whether it is the full one, whatever the script chose.</returns>
    public bool Take(string? state, object save) {
        if (!Due || state != "Talk Dlg") return false;
        Due = false;
        _heardIn = save;
        return true;
    }

    private object? _heardIn;
}
