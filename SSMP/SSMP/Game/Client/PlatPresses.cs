namespace SSMP.Game.Client;

/// <summary>What another player's copy does this step to a platform that sinks or tilts by its FSM.</summary>
internal enum PlatPress {
    None,

    /// <summary>It lands: the platform's own landing (dust, creak), then down after the copy.</summary>
    Land,

    /// <summary>It already stood there and nobody else holds it down: down again, with no landing.</summary>
    Hold,

    /// <summary>It leaves: the platform comes up as when its hero steps off.</summary>
    Release,

    /// <summary>This game's own hero lands on the platform the copy held: the hero's landing, and down after the hero.</summary>
    HeroLands
}

/// <summary>
/// (coop, 0.7.1 looks, S45) The platforms that sink (depress_plat) or tilt (tilt_plat) by an FSM wait for a collision
/// with this game's own hero, which another player's copy never makes. RemoteTouches asks this once a physics step for
/// each one a copy stands on or just left. This game's own hero goes first: with both on one platform, each screen
/// follows its own. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class PlatPresses {
    /// <summary>on, wasOn: the copy stands on it now, and stood on it last step; held: this copy holds it down; byOther:
    /// another player's copy does; heroOn: this game's own hero stands on it.</summary>
    internal static PlatPress Decide(string state, bool on, bool wasOn, bool held, bool byOther, bool heroOn) {
        if (heroOn) return held ? PlatPress.HeroLands : PlatPress.None;
        if (!on) return held ? PlatPress.Release : PlatPress.None;
        if (byOther || state is not ("Idle" or "Up")) return PlatPress.None;
        return wasOn ? PlatPress.Hold : PlatPress.Land;
    }
}
