using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.1) A wish's progress shown once for one event. A kill both games count shows in each of them, and each tells the
/// others: whichever comes second within <see cref="WindowS"/> is left out. This game's own two always both show.
/// (0.7.2) So do a wish taken and one finished, each under its own key (<see cref="Change"/>).
/// </summary>
internal sealed class QuestUpdates {
    public const float WindowS = 10f;

    private readonly Dictionary<string, (float At, bool Theirs)> _shown = new();

    /// <summary>Whether that wish's progress shows now: another player's (theirs) or this game's own.</summary>
    public bool Shows(string quest, bool theirs, float now) {
        if (_shown.TryGetValue(quest, out var last) && (theirs || last.Theirs) && now - last.At < WindowS && ShowsOnce()) {
            return false;
        }

        _shown[quest] = (now, theirs);
        return true;
    }

    /// <summary>The key of a wish taken or finished, apart from its progress (the wish's name alone).</summary>
    public static string Change(string quest, bool done) => quest + (done ? " finished" : " taken");

    /// <summary>The switch quest_messages+once skips: both show.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsOnce() => true;
}
