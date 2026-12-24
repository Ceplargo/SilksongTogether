using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.1 world, NOTES 3232) The pure part of BrokenProps' live word: which props that broke in this game are named to the
/// room's other players, and when. Each waits Wait seconds, so the other game's own break (the copy of the swing) comes
/// first and is seen and heard as before; those of one moment (Together) go in one message.
/// </summary>
internal sealed class BrokenNews {
    public const float Wait = 0.5f, Together = 0.2f;

    private readonly List<(int Prop, float At)> _waiting = [];

    /// <summary>Whether any break waits: asked each frame, so Due and its lists are only made then.</summary>
    public bool Waiting => _waiting.Count > 0;

    /// <summary>This prop broke here now.</summary>
    public void Broke(int prop, float now) => _waiting.Add((prop, now));

    /// <summary>Another player's game named it: they know.</summary>
    public void Known(int prop) => _waiting.RemoveAll(w => w.Prop == prop);

    /// <summary>The room is gone.</summary>
    public void Clear() => _waiting.Clear();

    /// <summary>The props to name now, each once: none until the first has waited Wait and Together.</summary>
    public List<int> Due(float now) {
        if (_waiting.Count == 0 || now - _waiting[0].At < Wait + Together) return [];
        var due = _waiting.Where(w => now - w.At >= Wait).Select(w => w.Prop).ToList();
        _waiting.RemoveAll(w => now - w.At >= Wait);
        return due;
    }
}
