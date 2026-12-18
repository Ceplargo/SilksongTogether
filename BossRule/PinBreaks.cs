using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.7 hits) Which of the Widow's Ground Pins a game tells the room it broke, and which it breaks for the scene host's.
/// Each game breaks its own pins as her ground bells' spikes cross them (BreakableBreaker, a scene object, which SSMP
/// never sends); in the scene host's game a holder its own trigger raised once broke Ground Pin (6) 1.9 s before the
/// friend's (the sweeps 2026-12-11_092610 and _134959). Unity-free, so it is tested without the game.
/// </summary>
internal sealed class PinBreaks {
    private const string Whole = "whole";
    private const string Broken = "broken";
    private readonly RiseWatch _watch = new(Whole, Broken);
    private readonly HashSet<string> _told = new();
    private int _looks;

    /// <summary>How many looks for the room's pins a visit makes before it stops: 5 s at one each 0.5 s (its
    /// objects load a moment after its name changes; a version of the room with none is not searched all visit).
    /// </summary>
    public const int MaxLooks = 10;

    /// <summary>Whether this game looks for the room's pins again (it has found none yet).</summary>
    public bool Looks() => _looks++ < MaxLooks;

    /// <summary>A pin as this game sees it now: whether it is to tell the room the pin broke (it went from whole to
    /// broken since the last look, in a game that does not follow the scene host; one first seen broken is not).</summary>
    public bool Sends(string pin, bool broken, bool follows) =>
        _watch.Rose(pin, broken ? Broken : Whole, quick: false) && !follows;

    /// <summary>The scene host's game broke that pin.</summary>
    public void Told(string pin) => _told.Add(pin);

    /// <summary>Whether this game breaks that pin now: it follows the scene host, whose game broke it, and it is whole
    /// here.</summary>
    public bool Due(string pin, bool broken, bool follows) => follows && !broken && _told.Contains(pin);

    /// <summary>A new room: nothing seen or told yet.</summary>
    public void Clear() {
        _watch.Clear();
        _told.Clear();
        _looks = 0;
    }
}
