using System.Collections.Generic;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6 world A, 6d A) A StageFollowed stage's own FSM that picks its objects and sets them off, held in the
/// other games while the scene host's follow leads (ThrownComponent.HoldsStageSender). Unity-free, so it is tested
/// without the game.
/// </summary>
internal static class StagePicks {
    /// <summary>
    /// Each enemy's such FSMs. The Skull King's Boulders Battle Drop, sent DROP by the friend's copy of his stomp, picked a
    /// boulder the host's word had just switched on there and sent it DROP, which shook it (heard) before the follow set it
    /// back (NOTES 1302's fault (b)): the whole FSM is off. (coop, 0.7.1 looks; NOTES 2973) Trobbio's fireworks and
    /// trapdoor bursts: the friend's stage set off its own random picks beside the host's. The follow hid each before it
    /// was drawn, but its warning was heard or its shake felt, and one the host used next ran early, came back and showed
    /// its blast's hurt box alone. Only their picks are held: the same FSMs play the stage's glitter, and send the boss
    /// FINAL BURST. (coop, 0.7.1 hits) The Cogwork Dancers' dive patterns (DanceDives).
    /// </summary>
    public static readonly Dictionary<string, (string Container, string Fsm, bool PicksOnly)[]> Senders = new() {
        // (0.7.3) which beams fire and which platforms drop, sink or rise: the scene host's, to her death's last drop
        // (coop, 0.7.3) the Blue Whale's vines: which grow, and where. Its grow sound plays on
        ["Blue Whale Boss"] = [(Vines, "Control", true)],
        ["Blue Angel"] = [("RapidShot Control", "Control", false), ("Drop Plat Control", "Control", true)],
        ["Skull King"] = [("Boulders Battle", "Drop", false)],
        ["Trobbio"] = [("Flare Glitter", "Control", true), ("Trapdoor Bursts", "Control", true)],
        ["Tormented Trobbio"] = [("Flare Glitter", "Control", true), ("Trapdoor Bursts", "Control", true)],
        [DanceDives.Dancer] = [.. System.Array.ConvertAll(DanceDives.Patterns, p => (p, "Control", true)), ("", "Control", true)],
        // (0.7.1 sounds B) and the Clover arena's ring, as the Cogwork one's
        [DanceDives.Clover[0].Stage] = [.. System.Array.ConvertAll(DanceDives.Clover[0].Patterns, p => (p, "Control", true)), ("", "Control", true)],
        [DanceDives.Clover[1].Stage] = System.Array.ConvertAll(DanceDives.Clover[1].Patterns, p => (p, "Control", true))
    };

    /// <summary>
    /// (0.7.3) Whether a PicksOnly FSM's word to an object is muted: sent, with its delay, as one nobody knows. The Blue Angel's
    /// platforms' picker shakes the screen until its last delayed DROP or SINK is out, so its sends can't be left out.
    /// </summary>
    public static bool Mutes(string picker, string word) =>
        picker == "Drop Plat Control" && word is "DROP" or "SINK" or "LIFT";

    private const string Vines = "Vine Sets";

    /// <summary>What a muted word begins with.</summary>
    public const string Muted = "(coop) held ";

    /// <summary>
    /// Whether an action of a PicksOnly FSM sets a pick off. Not in Trobbio's Final Flare states, at his death: the same
    /// five in every game, each made harmless by the same state's SetFsmBool. The Cogwork Dancers' arena (picker) holds
    /// its combo's ring and sound alone, which come with the dancers' own state (DanceArena).
    /// </summary>
    public static bool Holds(string state, string action, string picker = "") =>
        picker == DanceDives.Arena
            ? state == DanceDives.Combo && action is ("ActivateGameObject" or "PlayAudioEvent") && DanceDives.FollowsRing()
            : picker == Vines
                ? action is "SetPosition2d" or "SendEventByName" // where a vine stands, and its GROW or GROW ALT
            : StageSparks.Holds(picker, action) || action is "ActivateGameObject" or "ActivateGameObjectDelay" && !state.StartsWith("Final Flare");
}
