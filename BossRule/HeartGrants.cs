using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7 sounds B, NOTES 2152/2154) The server's one giver of a Silk Heart's +1 per run. The game alone sets the heart's
/// win flag only at its return from the memory (Bone_05's Battle End End, reached from Silk Heart Memory Return), with
/// the heart's add beside it. In coop the first game back set the shared flag while its own add was skipped as the
/// leader's (MemoryReward), so a leader that never came back (the host's game quit inside the memory: its quit saves
/// first) left the flag on disk without the heart. Now each game in the run asks at its own add, and the run's first
/// ask is granted: the heart comes with the flag, from one game, so the additive share of silkRegenMax cannot double.
/// A grant is open until its game says it gave; a grantee gone before that passes it to the next that asked in the run,
/// or to the next to ask. A run is a leader's (its first cutscene state, seq 1, opens it). Unity-free for the tests.
/// </summary>
internal sealed class HeartGrants {
    /// <summary>An ask's leader when the asker leads the run itself (a game knows no id of its own).</summary>
    public const ushort Me = ushort.MaxValue;

    private sealed class Run {
        public ushort? Grantee;
        public bool Given;
        public readonly List<ushort> Waiting = new();
    }

    private readonly Dictionary<(string Name, ushort Leader), Run> _runs = new();

    /// <summary>A leader's run of a heart started: any earlier run of it by that leader is over.</summary>
    public void Opened(string name, ushort leader) => _runs[(name, leader)] = new Run();

    /// <summary>Whether asker gives the run's heart now (oneGrant off: every ask, the twin's fault).</summary>
    public bool Ask(ushort asker, string name, ushort leader, bool oneGrant = true) {
        if (leader == Me) leader = asker;
        if (!_runs.TryGetValue((name, leader), out var run)) _runs[(name, leader)] = run = new Run();
        if (!oneGrant) return true;
        if (run.Grantee == null && !run.Given) {
            run.Grantee = asker;
            return true;
        }

        if (run.Given || run.Grantee == asker) return !run.Given;
        if (!run.Waiting.Contains(asker)) run.Waiting.Add(asker);
        return false;
    }

    /// <summary>The grantee gave (its add is sent): the run's heart is given.</summary>
    public void Given(ushort giver, string name, ushort leader) {
        if (leader == Me) leader = giver;
        if (!_runs.TryGetValue((name, leader), out var run) || run.Grantee != giver) return;
        run.Given = true;
        run.Waiting.Clear();
    }

    /// <summary>A player left the game: each open grant of theirs goes to the next that asked (to grant now).</summary>
    public IReadOnlyList<(ushort To, string Name)> Gone(ushort player) {
        var passed = new List<(ushort, string)>();
        foreach (var ((name, _), run) in _runs.Select(p => (p.Key, p.Value))) {
            run.Waiting.Remove(player);
            if (run.Given || run.Grantee != player) continue;
            run.Grantee = null;
            if (run.Waiting.Count == 0) continue;
            run.Grantee = run.Waiting[0];
            run.Waiting.RemoveAt(0);
            passed.Add((run.Grantee.Value, name));
        }

        return passed;
    }
}
