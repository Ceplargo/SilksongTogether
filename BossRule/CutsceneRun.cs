using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// One cutscene FSM of this game's room as the games follow each other's (cutscenes.json): whether it has started
/// (entered one of its start states, on its own or by a follow), whether it leads (it started on its own: its player set
/// the cutscene off), the states it entered since, and whether a state another game's FSM entered moves this one there.
/// Each game runs its own cutscene on its own hero; a follow only keeps them in step past what waits for one player (a
/// talk's press, a bind, a trigger only that player's hero touched). One game leads a run: had a follower told its own
/// states too, a state it skipped by a follow would have sent the leader back (the Silkspear shrine's dialogue twice).
/// </summary>
internal sealed class CutsceneRun {
    private readonly IReadOnlyCollection<string> _starts;
    private readonly IReadOnlyCollection<string> _skip;
    private readonly IReadOnlyCollection<string> _bossTells;
    private readonly HashSet<string> _entered = new();
    private readonly IReadOnlyList<string> _takenOver;
    private readonly bool _oneChoice;
    private ushort _seen;
    private bool _ranBoss;

    /// <param name="skip">States never followed (a crest's To Memory: it branches away only in its own update).</param>
    /// <param name="bossTells">States the game that runs the room's boss tells, following or not (the catalog's
    /// boss_tells), and every game follows.</param>
    /// <param name="oneChoice">(0.5.1 world B) The run starts at a player's choice (Grand Mother Silk's bind or
    /// Needolin): the first game to choose decides for every game. A leader that does not run the room's boss gives way
    /// to another game's start (a choice made in the same moment ends as the scene host's), and a following game's own
    /// presses are held (<see cref="HoldsInput"/>).</param>
    /// <param name="takenOver">(0.7.4) States that move the boss (the catalog's taken_over), <see cref="TakesOver"/>.</param>
    public CutsceneRun(IEnumerable<string> starts, IEnumerable<string>? skip = null, IEnumerable<string>? bossTells = null,
        bool oneChoice = false, IEnumerable<string>? takenOver = null) {
        _oneChoice = oneChoice;
        _takenOver = (takenOver ?? Enumerable.Empty<string>()).ToList();
        _starts = starts.ToList();
        _skip = (skip ?? Enumerable.Empty<string>()).ToList();
        _bossTells = (bossTells ?? Enumerable.Empty<string>()).ToList();
    }

    public bool Started { get; private set; }

    /// <summary>Whether this game's run started on its own (its player set the cutscene off): it leads, others follow it.</summary>
    public bool Leads { get; private set; }

    /// <summary>(0.5.1 world B) Whether this game's FSM is kept from its own player's presses: a one-choice run this
    /// game follows. Her Needolin states cancel when this game's Needolin is not held (ListenForDreamNail's isNotPressed),
    /// which dropped a follower back to her Snare Prompt.</summary>
    public bool HoldsInput => _oneChoice && Started && !Leads;

    /// <summary>How many states this run told the other games: the last one's number.</summary>
    public ushort Sent { get; private set; }

    /// <summary>
    /// This game's FSM entered a state, on its own or by a follow (<paramref name="followed"/>): whether the other games
    /// in the room are told, which they are of each state a leading run's FSM entered first and on its own.
    /// </summary>
    /// <remarks>(0.5 enemies B) A boss_tells state the game that runs the room's boss entered on its own is told by it
    /// even as a follower, under the number of its run's last told (the others follow it whatever their numbers).</remarks>
    public bool Entered(string state, bool followed, bool runsBoss = false) {
        if (!Started && _starts.Contains(state)) {
            Started = true;
            Leads = !followed;
        }

        if (!(Started && _entered.Add(state) && !followed)) return false;
        if (!Leads) return runsBoss && _bossTells.Contains(state);
        Sent++;
        return true;
    }

    /// <summary>(0.7.2) This game's hero was taken for a scene its fight started here (<see cref="StartedByFight"/>).</summary>
    public bool HeroTaken { get; set; }

    /// <summary>
    /// Whether this game gives its hero back at the release: a following game, one whose hero was taken by hand, or one
    /// that does not run the room's boss (whose own start would give it back).
    /// </summary>
    public bool GivesBack(bool runsBoss) => !Leads || HeroTaken || !runsBoss;

    /// <summary>
    /// (0.7.2) Whether another player's press set this scene off, though this game's run started on its own: its fight's
    /// gate started it here (StartGate.FollowOtherStart), so no press took this game's hero. Asked as the other game's
    /// start arrives, while this one is still in it.
    /// </summary>
    public bool StartedByFight(string state, string current) => Leads && state == current && _starts.Contains(state);

    /// <summary>
    /// (0.7.4, NOTES 4104) Asked every frame: the state this game's FSM goes to again as this game takes over the room's boss
    /// in the middle of the states that move it, or null. They moved the original while it was off here, and the takeover puts
    /// it where the game that left had it: the First Sinner never fell, and the player who waited for her landing stayed held.
    /// </summary>
    public string? TakesOver(bool runsBoss, string current) {
        var takes = runsBoss && !_ranBoss;
        _ranBoss = runsBoss;
        return takes && Started && _takenOver.Contains(current) ? _takenOver[0] : null;
    }

    /// <summary>
    /// (0.7.4, NOTES 4430) Asked every frame: whether this game's FSM, now in <paramref name="current"/>, goes back to the
    /// crest's message its player has still to close. The boss's own machine starts at Idle as this game takes him over, and
    /// SSMP's copy, whose machine waited for the press, goes: the Pirate Captain's shrine kept that player for good.
    /// </summary>
    public bool BackToMessage(string current) =>
        current == "Idle" && _entered.Contains(Message) && !_entered.Contains(MessageClosed);

    public const string Message = "Crest Upgrade Msg", MessageClosed = "Reload Scene";

    /// <summary>(0.7.3) Whether a start that comes in behind later states is still followed.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // flea_festival+late switches it off with a patch (it then reads false)
    public static bool TakesLateStarts() => true;

    /// <summary>
    /// Another game's FSM entered a state, the <paramref name="seq"/>-th its leader told: whether this game's FSM, now in
    /// <paramref name="current"/>, goes there. A leading run follows nobody; before its start only to a start (never into
    /// the middle); once started by a follow to each state it has not entered, so it never starts twice or goes back to a
    /// state it passed. A state told before one already seen (a resend that came in late) moves nothing.
    /// </summary>
    public bool Follows(ushort seq, string state, string current, bool runsBoss = false) {
        // (0.5 enemies B) a state the boss's own move brings: followed by any started game, the leader too, that has not
        // reached it, whatever its number (the game that runs the boss numbers it, not the leader)
        if (_bossTells.Contains(state)) return Started && state != current && !_entered.Contains(state);
        // (0.7.3, NOTES 3767) before the start nothing is noted: a start sent again after a loss comes in behind the states
        // told since, and a run told later begins at 1 again
        if (!Started && !_starts.Contains(state) && TakesLateStarts()) return false;
        if (seq <= _seen) return false;
        _seen = seq;
        // (0.5.1 world B) two games chose in the same moment: the one that does not run the room's boss gives way, and
        // goes to the other's choice unless it is past it already
        if (_oneChoice && Leads && !runsBoss && _starts.Contains(state)) {
            Leads = false;
            return state != current && !_entered.Contains(state);
        }
        return !_skip.Contains(state) && !Leads && state != current && (Started ? !_entered.Contains(state) : _starts.Contains(state));
    }
}
