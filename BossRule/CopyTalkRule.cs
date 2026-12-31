using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.1 World, S27 and S29; NOTES 2808) Two characters whose body one game runs, the room's scene host's, and who could
/// be talked to in that game alone: Garmond in the Grand Library (his spar's question) and the resting Song Knight. A
/// player who sees SSMP's copy now has the talk there, in its own game; the scene host's game lets one player talk at a
/// time and carries out what the talk brings (CopyTalk). (0.7.4) The sleeping Second Sentinel of the High Halls is a third:
/// her talk wakes her and starts her fight. Unity-free for the tests.
/// </summary>
internal static class CopyTalkRule {
    public const string Prefix = "CopyTalk:";

    /// <summary>A following game's words: for the scene host's state, and its player's talk started, ended, taken to its
    /// yes, or (the Second Sentinel) to where she wakes. The scene host's: its state (<see cref="Word"/>), a talk refused.</summary>
    public const string Ask = "ask", Start = "start", End = "end", Yes = "yes", State = "state", No = "no", Up = "up";

    /// <summary>One of them: its body's object and Control, its talk's child ("" for the body itself) and FSM, the state a
    /// talk ends in with its result, and the body states of a fight's end (a fight only Garmond has).</summary>
    internal record Talker(string Body, string Child, string Fsm, string Done, string[] NoSpar);

    public static readonly Talker Garmond = new("Garmond Fighter", "Citadel Library NPC", "Dialogue", "Battle Start",
        ["Init", "Dormant", "Cit NPC", "Cit WalkTo", "Citadel Unalart Idle", "Hornet Defeated", "Death NPC"]);

    public static readonly Talker Knight = new("Song Knight Resting NPC", "", "Control", "End Dialogue", []);

    public static readonly Talker Sentinel = new("Song Knight", "Meet NPC", "Control", "Become Active", []);

    /// <summary>The states her talk passes through, in a game that shows the copy.</summary>
    public static readonly string[] HerTalk = ["Sleeping", "Hornet Call", "Call End", "Wake", "Bow", "Bowing", "Dialogue", "Dialogue End"];

    public static Talker? In(string? room) => room switch {
        "Library_09" => Garmond,
        "Song_24" or "Song_07" or "Hang_02" => Knight,
        "Hang_17b" => Sentinel,
        _ => null
    };

    /// <summary>The state a copy's talk FSM waits in while its body stands in this state, or "": no talk now.</summary>
    public static string Waits(Talker talker, string body) => talker == Garmond
        ? body == "Cit NPC" ? "Idle" : ""
        : talker == Sentinel ? body is "Sleeping" or "Bowing" ? body : ""  // asleep, or awake as her player left the talk
        : body switch {
            "Idle" => "Idle",  // asleep: the talk wakes him
            "Bowing Idle" or "Sing" or "Sing End" => "Bowing Idle",  // awake already (a needolin, a talk broken off)
            _ => ""
        };

    /// <summary>Whether his spar with the players is on.</summary>
    public static bool Sparring(Talker talker, string body, bool heroBattle) => heroBattle && !talker.NoSpar.Contains(body);

    /// <summary>The state with no way out he stands in once he beat the player whose game ran him, and the one he gives a
    /// spar up from. The game alone loads the room again there.</summary>
    public const string Won = "Hornet Defeated", GivesUp = "Citadel Unalart Idle";

    /// <summary>Whether he is to go on from there: in the game of a player still up, once his pose was seen. Not inlined:
    /// copy_talk+stuck's twin skips it (it then reads false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Stuck(Talker talker, string body, bool heroUp, float stood) =>
        talker == Garmond && body == Won && heroUp && stood >= 3f;

    public static string Word(string waits, string who, bool spar) => $"{State}|{waits}|{(spar ? "1" : "0")}|{who}";

    /// <summary>A word's kind and its parts; a name keeps its own bars.</summary>
    public static (string Kind, string Waits, bool Spar, string Who) Parse(string word) {
        var kind = word.Split('|')[0];
        if (kind != State) return (kind, "", false, word.Length > kind.Length ? word.Substring(kind.Length + 1) : "");
        var parts = word.Split(new[] { '|' }, 4);
        return parts.Length < 4 ? (kind, "", false, "") : (kind, parts[1], parts[2] == "1", parts[3]);
    }

    /// <summary>Whether a copy offers its talk: he waits for one and nobody else has it.</summary>
    public static bool Offers(string waits, string who, string me) => waits != "" && (who == "" || who == me);
}

/// <summary>Who talks to him, in the scene host's game: one player at a time, the first to ask.</summary>
internal sealed class TalkTurn {
    public string Who { get; private set; } = "";

    /// <summary>A player's talk starts: whether it has the turn.</summary>
    public bool Take(string who, bool waits) {
        if (Who == who) return true;
        if (Who != "" || !waits) return false;
        Who = who;
        return true;
    }

    /// <summary>A player's talk is over, or the player gone: whether it had the turn. A turn nobody holds is anyone's: a
    /// talk begun under the last scene host ends under the next.</summary>
    public bool Give(string who) {
        if (Who != who && Who != "") return false;
        Who = "";
        return true;
    }
}
