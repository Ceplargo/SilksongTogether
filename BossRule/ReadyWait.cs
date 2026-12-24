using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (coop) Which players' games have a room's boss (they said so: BossReady), and whether a held fight may start: every
/// other player in the arena has it, or <see cref="TimeoutS"/> seconds passed since all were in. A slow PC loads a boss
/// scene after its hero takes control (Greymoor_05_boss 5.6 s after the room, NOTES 302), so a start then left that
/// game without the boss's first throws (0.3.18 gate: Moorwing 7.9 s late).
/// </summary>
internal sealed class ReadyWait {
    /// <summary>
    /// Seconds a fight waits at most for a game that lacks the boss, after which it starts anyway and that game catches up
    /// when she comes. It ends at once when that player leaves the arena, quits or loses the connection (they are not in
    /// it any more). (0.7.1 hits, K10) 15 s: real loads took 5.6 to about 8 s after the room, and at 5 s a slow game
    /// still missed her first throws.
    /// </summary>
    public const float TimeoutS = 15f;

    private readonly HashSet<(ushort Id, string Scene)> _ready = new();
    private float? _since;

    public void Ready(ushort id, string scene) => _ready.Add((id, scene));

    public void Forget(ushort id) => _ready.RemoveWhere(r => r.Id == id);

    public void Clear() {
        _ready.Clear();
        _since = null;
    }

    /// <summary>A new hold: the timeout counts again from the next time all are in.</summary>
    public void Restart() => _since = null;

    public List<ushort> Missing(string scene, IEnumerable<ushort> inArea) =>
        inArea.Where(id => !_ready.Contains((id, scene))).ToList();

    /// <summary>
    /// Whether the held start may go now: the players in the arena (not this game's) all have the boss, or the timeout ran
    /// out since this hold first found one without it.
    /// </summary>
    public bool MayGo(string scene, IEnumerable<ushort> inArea, float now) {
        if (Missing(scene, inArea).Count == 0) return true;
        _since ??= now;
        return now - _since.Value >= TimeoutS;
    }

    /// <summary>
    /// (0.7.1 hits, K10) Whether the room is told now that the fight waits for a game still loading its boss: once a
    /// hold (told: already said) and only past <see cref="TellS"/> s, since an ordinary load is shorter.
    /// </summary>
    public bool Tells(float now, bool told) => !told && _since is { } since && now - since >= TellS;

    /// <summary>Seconds a hold waits before it says why: past most loads the gates measured (0.35 to 3.37 s).</summary>
    public const float TellS = 2f;
}
