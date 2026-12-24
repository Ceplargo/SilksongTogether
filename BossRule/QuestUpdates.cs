using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.1) A wish's progress shown once for one event. A kill both games count shows in each of them, and each tells the
/// others: whichever comes second within <see cref="WindowS"/> is left out. This game's own two always both show.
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

    /// <summary>The switch quest_messages+once skips: both show.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsOnce() => true;
}
