using System;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.1 World, NOTES 3236) A player another player's cutscene holds takes no enemy hit until control is back: at the
/// Reaper's shrine the held friend lost 3 of 5 masks to the room's enemies during the crest's message. Asked each frame,
/// so it ends with the hold however that ends: control back, a death, the cutscene's own end or cancel, the room left or
/// the connection gone (<see cref="End"/>), and <see cref="LimitS"/> at the latest.
/// </summary>
internal sealed class HeldSafe {
    /// <summary>The longest one hold lasts, in s (the longest held seen: the Reaper's 27 s).</summary>
    public const float LimitS = 120f;

    private readonly Action<bool> _safe;
    private float? _since;

    /// <param name="safe">Puts this mod's own reason to be safe on the hero, or takes it off; the game's own stay.</param>
    public HeldSafe(Action<bool> safe) => _safe = safe;

    /// <summary>A follow took this game's hero, unless it still has control.</summary>
    public void Hold(bool control, float now) {
        if (control || _since != null) return;
        _since = now;
        _safe(true);
    }

    /// <summary>Once per frame. On again each frame: the game clears its reasons as a room reloads (LeavingScene).</summary>
    public void Frame(bool control, bool dead, float now) {
        if (_since is not { } since) return;
        if (control || dead || now - since >= LimitS) End();
        else _safe(true);
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // cutscene_safe's second twin switches it off: never hurtable again
    public void End() {
        if (_since == null) return;
        _since = null;
        _safe(false);
    }
}
