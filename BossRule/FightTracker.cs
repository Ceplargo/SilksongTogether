using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// What happens to players of a boss fight: they watch (one went down while others fight on), come back (the boss
/// was beaten) or die normally (everyone is down, or the last fighter left). (0.7.2) Outside a listed fight: they lie
/// down (a friend stands in the room) or die after all. In both, a friend revives them (Players: who, then by whom).
/// (0.7.3) On, Off: whether the room's fight is on, to a player who comes in; Off to the whole room when the last fighter
/// walks out with nobody watching.
/// </summary>
internal enum OutcomeKind {
    Watch,
    Won,
    Wiped,
    Down,
    Revived,
    Died,
    On,
    Off
}

/// <summary>Word (0.7.3): for On, Off and a fight's end, the count of that room's starts and ends so far, so a game can
/// tell an old word that was lost and sent again from the newest one.</summary>
internal record FightOutcome(OutcomeKind Kind, IReadOnlyList<ushort> Players, ushort Word = 0);

/// <summary>A connected player and the room they are in, as the server knows it.</summary>
internal record PlayerAt(ushort Id, string Scene);

/// <summary>
/// What the local player does when a fight ends.
/// </summary>
internal enum ReturnAction {
    None,
    ComeBack,
    DieAfterAll
}

internal static class OutcomeRule {
    /// <summary>
    /// A watcher comes back from a win and dies normally after a wipe, whether or not the outcome names them (a down
    /// that reached the server after the boss died is in no outcome); anyone else does nothing.
    /// </summary>
    public static ReturnAction ForLocal(bool watching, OutcomeKind kind) => !watching ? ReturnAction.None : kind switch {
        OutcomeKind.Won => ReturnAction.ComeBack,
        OutcomeKind.Wiped => ReturnAction.DieAfterAll,
        _ => ReturnAction.None
    };
}

/// <summary>
/// One room's listed boss fight as the server sees it: who still fights, who watches, and how it ends. The server
/// keeps it, so it survives a scene host change. Unity-free.
/// </summary>
internal sealed class FightTracker {
    private readonly HashSet<ushort> _up = new();
    private readonly HashSet<ushort> _watchers = new();

    public bool Active { get; private set; }

    public string Scene { get; private set; } = "";

    public string Flag { get; private set; } = "";

    public ushort Word { get; private set; }

    public IReadOnlyCollection<ushort> Watchers => _watchers;

    public bool Watches(ushort id) => _watchers.Contains(id);

    /// <summary>
    /// A fight starts with these fighters. False, and nothing changes, while the room's fight is still on: a new scene
    /// host's game must not restart it and drop the watchers. down: those who lie down already (0.7.2): they watch.
    /// </summary>
    public bool Start(string scene, string flag, IEnumerable<ushort> fighters, IReadOnlyCollection<ushort>? down = null) {
        if (Active) return false;

        Scene = scene;
        Flag = flag;
        _up.Clear();
        _watchers.Clear();
        foreach (var id in fighters) (down?.Contains(id) == true ? _watchers : _up).Add(id);
        Active = _up.Count > 0;
        if (Active) Word++;
        else _watchers.Clear();  // all of them lie down: no fight to watch, their wait goes on
        return true;
    }

    /// <summary>
    /// A fighter went down: they watch while someone still fights, otherwise everyone who fought dies normally. A
    /// player who was not in the fight (or already watches) gets null: a normal death.
    /// </summary>
    public FightOutcome? Downed(ushort id) {
        if (!Active || !_up.Remove(id)) return null;

        _watchers.Add(id);
        return _up.Count > 0
            ? new FightOutcome(OutcomeKind.Watch, new[] { id })
            : End(OutcomeKind.Wiped, _watchers.ToList());
    }

    /// <summary>(0.7.2) A friend got this watcher up: they fight again. False for anyone else. Not inlined:
    /// revive_fight's twin skips it.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public bool Revived(ushort id) {
        if (!Active || !_watchers.Remove(id)) return false;
        _up.Add(id);
        return true;
    }

    /// <summary>
    /// A player left the room or the game. Once nobody fights, the watchers die normally; (0.7.3) with none, the fight is off.
    /// </summary>
    public FightOutcome? Left(ushort id) {
        if (!Active) return null;

        _up.Remove(id);
        _watchers.Remove(id);
        if (_up.Count > 0) return null;

        return End(_watchers.Count > 0 ? OutcomeKind.Wiped : OutcomeKind.Off, _watchers.ToList());
    }

    /// <summary>
    /// The boss was beaten: the watchers come back.
    /// </summary>
    public FightOutcome? BossDefeated() => Active ? End(OutcomeKind.Won, _watchers.ToList()) : null;

    private FightOutcome End(OutcomeKind kind, IReadOnlyList<ushort> players) {
        Active = false;
        Word++;
        _up.Clear();
        _watchers.Clear();
        return new FightOutcome(kind, players, Word);
    }
}

/// <summary>
/// The listed boss fight as one player's own game holds it, from the server's word of its start to its end. Unity-free.
/// </summary>
internal sealed class OwnFight {
    private readonly Dictionary<string, (bool On, ushort Word)> _news = new();  // by room, as the server last said

    public string? Scene { get; private set; }

    public ushort Self { get; set; }

    public HashSet<ushort> Fighters { get; private set; } = new();

    public void Start(string scene, ushort self, IEnumerable<ushort> fighters, ushort word) {
        Scene = scene;
        Self = self;
        Fighters = new HashSet<ushort>(fighters);
        News(scene, true, word);
    }

    /// <summary>
    /// (0.7.2) This player comes into a room: from another one than the fight's, the server counts them in it no more, and
    /// it says nothing when the last one leaves the boss alive. The fight's room is kept: a win by those who stayed still
    /// ends it. Not inlined: revive_fight's twin +left skips it.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public void EnterRoom(string room) {
        if (room != Scene) Fighters.Clear();
    }

    public void End() {
        if (Scene != null && _news.TryGetValue(Scene, out var known)) _news[Scene] = (false, known.Word);
        Scene = null;
        Fighters.Clear();
    }

    /// <summary>(0.7.3) Whether a fight is on in that room, this player in it or not.</summary>
    public bool On(string room) => _news.TryGetValue(room, out var known) && known.On;

    /// <summary>
    /// (0.7.3) The server's word on a room's fight: to one who comes in, and "off" as its last fighter walks out, which
    /// ends it for one who lies there too. Not inlined: revive_fight's twin +news skips it.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public void Told(string room, bool on, ushort word) {
        if (News(room, on, word) && !on && room == Scene) End();
    }

    /// <summary>(0.7.3) The connection ended: the next server counts its words from the start.</summary>
    public void Forget() {
        End();
        _news.Clear();
    }

    /// <summary>False for a word older than the room's last: it was lost and sent again.</summary>
    private bool News(string room, bool on, ushort word) {
        if (_news.TryGetValue(room, out var known) && word < known.Word) return false;
        _news[room] = (on, word);
        return true;
    }

    /// <summary>Whether this player, in that room now, fights there.</summary>
    public bool In(string? room) => Scene != null && Scene == room && Fighters.Contains(Self);
}

/// <summary>
/// The server's listed boss fights, one per room, and (0.7.2) the players who lie down in a room outside one, waiting for
/// a friend. SSMP calls the server add-on on its network thread, and for a player
/// who timed out on that player's send thread, so every call is locked. Unity-free.
/// </summary>
internal sealed class FightRooms {
    private readonly Dictionary<string, FightTracker> _fights = new();
    private readonly HashSet<ushort> _forGood = new();  // whose death here is one for good, till they are gone
    private readonly Dictionary<ushort, string> _down = new();  // outside a listed fight: the room they lie in

    /// <summary>
    /// A fight starts in a room with these fighters. False, and nothing changes, while that room's fight is on.
    /// </summary>
    public bool Start(string scene, string flag, IEnumerable<ushort> fighters, out ushort word) {
        lock (_fights) {
            if (!_fights.TryGetValue(scene, out var fight)) _fights[scene] = fight = new FightTracker();
            var starts = fight.Start(scene, flag, fighters, _down.Keys);
            word = fight.Word;
            if (!starts) return false;
            // (0.7.2) one who lay there as the fight began watches it: no more limit on their wait
            foreach (var id in _down.Where(d => d.Value == scene && fight.Watches(d.Key)).Select(d => d.Key).ToList()) _down.Remove(id);
            return true;
        }
    }

    public FightOutcome? Downed(string scene, ushort id) {
        lock (_fights) return Fight(scene)?.Downed(id);
    }

    /// <summary>(0.7.2) A player went down; waits: their game holds the death while a friend may come.</summary>
    /// <param name="forGood">(0.7.4) A death there is one for good: a Steel Soul save, and no memory.</param>
    public FightOutcome? Downed(string scene, ushort id, bool waits, IReadOnlyList<PlayerAt> players, bool forGood = false) {
        lock (_fights) {
            if (IsDown(id)) return null;
            if (forGood) _forGood.Add(id);
            if (Fight(scene)?.Downed(id) is { } outcome) return WithLying(scene, outcome);
            if (!waits || !Standing(players, id).Any(p => p.Scene == scene)) return Dies(id, players);
            _down[id] = scene;
            return new FightOutcome(OutcomeKind.Down, new[] { id });
        }
    }

    /// <summary>(0.7.2) A friend held Up long enough beside a downed player: who gets up, and who pays.</summary>
    public FightOutcome? Revive(string scene, ushort target, ushort by, IReadOnlyList<PlayerAt> players) {
        lock (_fights) {
            if (_forGood.Contains(target) || !Standing(players, target).Any(p => p.Id == by && p.Scene == scene)) return null;
            if (_down.TryGetValue(target, out var lies) && lies == scene) _down.Remove(target);
            else if (Fight(scene)?.Revived(target) != true) return null;
            return new FightOutcome(OutcomeKind.Revived, new[] { target, by });
        }
    }

    /// <summary>(0.7.2) A downed player's wait is over (its time, or their own wish).</summary>
    public FightOutcome? GaveUp(ushort id, IReadOnlyList<PlayerAt> players) {
        lock (_fights) return _down.Remove(id) ? Dies(id, players) : null;
    }

    /// <summary>(0.7.2) A player quit or dropped out; players: those who stay.</summary>
    public FightOutcome? Gone(ushort id, IReadOnlyList<PlayerAt> players) {
        lock (_fights) {
            _down.Remove(id);
            _forGood.Remove(id);
            return _down.Count == 0 || Standing(players, id).Any() ? null : AllDie();
        }
    }

    /// <summary>(0.7.2) Who lies in this room, for a player who comes in.</summary>
    public ushort[] DownIn(string scene) {
        lock (_fights) {
            return _down.Where(d => d.Value == scene).Select(d => d.Key)
                .Concat(Fight(scene)?.Watchers ?? (IEnumerable<ushort>) []).ToArray();
        }
    }

    /// <summary>(0.7.2) The server stopped: nothing of its players stays for the next one.</summary>
    public void Clear() {
        lock (_fights) {
            _fights.Clear();
            _down.Clear();
            _forGood.Clear();
        }
    }

    /// <summary>(0.7.3) Whether this room's fight is on, for a player who comes in. Null where none has been: no word.</summary>
    public FightOutcome? News(string scene) {
        lock (_fights) {
            return _fights.TryGetValue(scene, out var fight)
                ? new FightOutcome(fight.Active ? OutcomeKind.On : OutcomeKind.Off, [], fight.Word)
                : null;
        }
    }

    public FightOutcome? BossDefeated(string scene) {
        lock (_fights) return Fight(scene)?.BossDefeated() is { } won ? WithLying(scene, won) : null;
    }

    /// <summary>
    /// A player left the fights in every room but <paramref name="stillIn"/>: each room whose fight that ends.
    /// </summary>
    public List<(string Scene, FightOutcome Outcome)> Left(ushort id, string? stillIn = null) {
        var ended = new List<(string, FightOutcome)>();
        lock (_fights) {
            foreach (var fight in _fights.Values.Where(f => f.Active && f.Scene != stillIn)) {
                if (fight.Left(id) is { } outcome) ended.Add((fight.Scene, WithLying(fight.Scene, outcome)));
            }

            if (_down.TryGetValue(id, out var lies) && lies != stillIn) _down.Remove(id);
        }

        return ended;
    }

    /// <summary>A fight's end is the end too for one who lay in its room without being one of its fighters.</summary>
    private FightOutcome WithLying(string scene, FightOutcome outcome) {
        // a boss left alive (Off) ends no wait: a friend may come back to them
        var lying = outcome.Kind is OutcomeKind.Watch or OutcomeKind.Off ? [] : _down.Where(d => d.Value == scene).Select(d => d.Key).ToArray();
        foreach (var id in lying) _down.Remove(id);
        return lying.Length == 0 ? outcome : outcome with { Players = outcome.Players.Concat(lying).ToArray() };
    }

    /// <summary>(0.7.2) Whether that player is down, in a listed fight or outside one.</summary>
    public bool IsDown(ushort id) {
        lock (_fights) return _down.ContainsKey(id) || _fights.Values.Any(f => f.Active && f.Watches(id));
    }

    /// <summary>(0.7.4) Whether that player, quitting now, is dead for good: they died where a death is one.</summary>
    public bool Dying(ushort id) {
        lock (_fights) return _forGood.Contains(id);
    }

    private IEnumerable<PlayerAt> Standing(IReadOnlyList<PlayerAt> players, ushort but) =>
        players.Where(p => p.Id != but && !IsDown(p.Id));

    /// <summary>This player dies the usual way, and with nobody left standing so does everyone who lies waiting.</summary>
    private FightOutcome Dies(ushort id, IReadOnlyList<PlayerAt> players) =>
        new(OutcomeKind.Died, Standing(players, id).Any() ? new[] { id } : AllDie().Players.Prepend(id).ToArray());

    private FightOutcome AllDie() {
        var all = _down.Keys.ToArray();
        _down.Clear();
        return new FightOutcome(OutcomeKind.Died, all);
    }

    private FightTracker? Fight(string scene) => _fights.TryGetValue(scene, out var fight) && fight.Active ? fight : null;
}
