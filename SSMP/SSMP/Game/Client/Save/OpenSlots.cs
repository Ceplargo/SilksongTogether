using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Save.Complex;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.7.4) A crest slot one player opens with a Memory Locket opens for every player: the lockets are one shared count.
/// The opened slots travel as one more member of the shared crests (<see cref="Member"/>, a bit for each slot), so a
/// slot once open stays open. Free of Unity types; the game's side is OpenSlots.Hook.cs.
/// </summary>
internal static partial class OpenSlots {
    /// <summary>The crests' member that holds the opened slots, a bit each.</summary>
    public const string Member = "OpenSlots";

    /// <summary>The PlayerData field of the crests.</summary>
    public const string Crests = "ToolEquips";

    /// <summary>The Memory Locket's name in the Collectables.</summary>
    public const string Locket = "Crest Socket Unlocker";

    private const string Marker = "slot:";

    /// <summary>In the host's OwnScenes list (kept in its own save, as the lockets): the old save's slots are joined.</summary>
    private const string JoinedMark = "slots:joined";

    /// <summary>
    /// The marker of the slots this player just paid for, or "": the server keeps a slot for the first who paid
    /// (ActionClaims) and gives a second one's locket back. Not the slots a crest comes with or takes over from the
    /// version before it.
    /// </summary>
    /// <param name="before">The crests at the last read.</param>
    /// <param name="after">The crests now.</param>
    /// <param name="locked">The slots of a crest that a locket opens.</param>
    /// <param name="family">The first version of a crest: an upgrade takes its slots over.</param>
    public static string Paid(Projection before, Projection after, Func<string, int> locked, Func<string, string> family) =>
        string.Join(",", after.SelectMany(crest => {
            var was = before.TryGetValue(crest.Key, out var members) ? members : [];
            var paid = Value(was, "IsUnlocked") == 1
                ? Value(crest.Value, Member) & ~Value(was, Member) & locked(crest.Key)
                : 0;
            return Slots(paid).Select(slot => $"{Marker}{family(crest.Key)}:{slot}");
        }));

    /// <summary>Whether a marker is a slot's: kept for its player for good, since a slot is paid for once.</summary>
    public static bool IsSlot(string marker) => marker.StartsWith(Marker, StringComparison.Ordinal);

    /// <summary>What each player has stored, read; one that can't be read costs only its own player.</summary>
    public static List<TOut> Readable<TIn, TOut>(IEnumerable<TIn> stored, Func<TIn, TOut> read, Action<Exception> lost) {
        var all = new List<TOut>();
        foreach (var one in stored) {
            try {
                all.Add(read(one));
            } catch (Exception e) {
                lost(e);
            }
        }

        return all;
    }

    /// <summary>
    /// The slots of a save from before 0.7.4, each player's own until then: what is open for everyone now, by crest
    /// family, and the lockets to give back, one for each player after the first who paid for the same slot. Once per
    /// save, or null. shortcut: a host's save put back to before this start pays again for slots its friends got since;
    /// give the loadouts a version if that is ever seen.
    /// </summary>
    /// <param name="marks">The host's list, changed in place.</param>
    /// <param name="players">Each player's opened slots by crest, only those a locket opens.</param>
    /// <param name="family">The first version of a crest.</param>
    public static (Dictionary<string, int> Open, int Back)? JoinOnce(
        List<string> marks, IEnumerable<IReadOnlyDictionary<string, int>> players, Func<string, string> family
    ) {
        if (marks.Contains(JoinedMark)) return null;

        var paid = players.SelectMany(player => player.GroupBy(p => family(p.Key), p => p.Value)
            .Select(g => (Family: g.Key, Slots: g.Aggregate(0, (all, slots) => all | slots)))).ToList();
        var open = paid.Where(p => p.Slots != 0).GroupBy(p => p.Family)
            .ToDictionary(g => g.Key, g => g.Aggregate(0, (all, p) => all | p.Slots));
        var back = paid.Sum(p => Slots(p.Slots).Count()) - open.Values.Sum(slots => Slots(slots).Count());
        marks.Add(JoinedMark); // only once every player is read: a failure before this is tried again at the next start
        return (open, back);
    }

    /// <summary>The numbers of the slots in a member's value.</summary>
    private static IEnumerable<int> Slots(int slots) => Enumerable.Range(0, 31).Where(i => (slots & 1 << i) != 0);

    private static int Value(Dictionary<string, int> members, string member) =>
        members.TryGetValue(member, out var value) ? value : 0;
}
