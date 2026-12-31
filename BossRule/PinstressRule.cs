using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 3773) The Pinstress asleep in the snow on Mount Fay (Peak_07). SSMP leaves the script of her talk, on a
/// child of her body, running in every game: each had its own count of hits, sleep, talk and yes, and the yes of a player
/// who saw the copy started no fight and held that player. Now the game that runs the room has the one script that
/// decides; it tells the others how she is, and theirs only show it (PinstressTalk). Unity-free for the tests.
/// </summary>
internal static class PinstressRule {
    public const string Prefix = "Pinstress:";

    /// <summary>How she is, as her game tells it.</summary>
    public const string Snow = "snow", Stand = "stand", Asleep = "asleep", Awake = "awake", Sing = "sing", Talk = "talk",
        Fight = "fight", After = "after", Gone = "gone";

    /// <summary>The states added to her script, with nothing in them: she waits while another player has her talk; and her
    /// fight is on, in a game that only shows her.</summary>
    public const string Held = "Coop Held", Fighting = "Coop Fighting";

    /// <summary>A state of her script (NPC Control) as one of these.</summary>
    public static string Mode(string? state, bool sitting) => state switch {
        null or "" or "Init" or "Met This Version?" or "Set Sing Text" or "Set Snow Sleep" or "Snow Sleep" or "Hit" or "Heavy Check" => Snow,
        "Wake 1" or "Wake 2" or "Wake 3" or "Meet Ready" => Stand,
        "Slump Down" => sitting ? Awake : Asleep,
        "Set Sitting" or "Sitting Asleep" or "Back to Sleep" => Asleep,
        "Wake To Idle" or "Start Sit Awake" or "Sitting Awake" or "Sing End" or "Startle" => Awake,
        "Sing" => Sing,
        "Accept" or "Battle Start" or Fighting => Fight,
        "Set Battle Ended" or "Set Battle Cancelled" or "Sitting Awake 2" => After,
        "Gone" => Gone,
        _ => Talk
    };

    /// <summary>Her state in the game that runs her: how she is, the hits she still takes in the snow, whether she sits and
    /// is beaten, and who has her talk.</summary>
    internal record Word(string Mode, int Hp, bool Sits, bool Beaten, string Who) {
        public override string ToString() => $"{State}|{Mode}|{Hp}|{(Sits ? 1 : 0)}|{(Beaten ? 1 : 0)}|{Who}";
    }

    /// <summary>A following game's words: for her state, and its player's talk started, over, taken to its yes. Her game's:
    /// its state, a talk refused.</summary>
    public const string State = "state", Ask = "ask", Start = "start", End = "end", Yes = "yes", No = "no";

    /// <summary>A word's kind, the name in it (it keeps its own bars), and her state if it is one.</summary>
    public static (string Kind, string Who, Word? State) Parse(string word) {
        var kind = word.Split('|')[0];
        if (kind != State) return (kind, word.Length > kind.Length ? word.Substring(kind.Length + 1) : "", null);
        var p = word.Split(new[] { '|' }, 6);
        return p.Length == 6 && int.TryParse(p[2], out var hp) ? (kind, p[5], new Word(p[1], hp, p[3] == "1", p[4] == "1", p[5])) : ("", "", null);
    }

    /// <summary>The state her script goes to in a following game, from how she is there to how she is in her own; null: it
    /// stays. From null, one that has only just begun here (a player who came in, or took the room), straight to the state.
    /// </summary>
    public static string? Goes(string? from, Word to) => from == to.Mode ? null : to.Mode switch {
        Stand => from == Snow ? "Wake 1" : "Wake 3",
        Asleep => from switch {
            Stand => "Slump Down",
            Talk when !to.Sits => "Slump Down",
            Awake or Sing => "Back to Sleep",
            _ => "Set Sitting"
        },
        Awake => from switch { Asleep => "Wake To Idle", Sing => "Sing End", _ => "Start Sit Awake" },
        Sing => "Sing",
        Talk => Held,
        Fight => Fighting,
        After => to.Beaten ? "Set Battle Ended" : "Set Battle Cancelled",
        Gone => "Gone",
        _ => null
    };

    /// <summary>What a following game's script may not decide by itself: (state, event) of the ways out it loses. How she
    /// wakes, sits, sleeps and sings follows one player's place and needle there, and her fight's end goes to her game.</summary>
    public static readonly (string State, string Event)[] Cuts = [
        ("Hit", "WAKE"), ("Meet Ready", "SIT"), ("Sitting Asleep", "WAKE"), ("Sitting Awake", "FINISHED"),
        ("Sitting Awake", "SING"), ("Sitting Awake", "STARTLE"), ("Sing", "CANCEL"), ("Back to Sleep", "CANCEL"),
        ("Battle Start", "BATTLE ENDED"), ("Battle Start", "BATTLE CANCELLED")
    ];

    public static bool IsCut(string state, string? @event) => Cuts.Contains((state, @event ?? ""));

    /// <summary>Whether a player's talk may start as she is now.</summary>
    public static bool Waits(string mode) => mode is Stand or Asleep or Awake or After;
}
