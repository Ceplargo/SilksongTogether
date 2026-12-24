namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.5.1) The Architect's melody (Cog_09) clears the scaffold in every game. The puzzle's FSM ("puzzle cylinders",
/// Cylinder States) waits in Wait For Notify and tests HasMelodyArchitect only on entering it: set, its CANCEL goes to
/// Has Melody, which takes the scaffold away, sets the four cylinders complete and stops their choir. The doer's game
/// played the melody and went on from there; the other game's FSM stayed in Wait For Notify with its scaffold up and
/// solid until that player left the room and came back (probe_melody_scenes, both doers, NOTES 925). The value is
/// shared but only set the field. This part is kept free of Unity types so it can be tested without the game; the hook
/// is in MelodyArrival.Hook.cs.
/// </summary>
internal static partial class MelodyArrival {
    /// <summary>The value the Architect's melody sets.</summary>
    public const string Value = "HasMelodyArchitect";

    /// <summary>The puzzle's object and FSM.</summary>
    public const string Name = "puzzle cylinders";

    public const string Fsm = "Cylinder States";

    /// <summary>The state it waits in, and the game's own event there for the melody already had.</summary>
    public const string Waits = "Wait For Notify";

    public const string Event = "CANCEL";

    /// <summary>
    /// Whether a value arriving from another player sends this puzzle its CANCEL here: it arrived set, it is the
    /// Architect's melody, and this is the puzzle's FSM still waiting in Wait For Notify. A puzzle already past it (its
    /// melody playing, or Has Melody's states) is left alone.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Cancels(bool value, string name, string objectName, string fsm, string? state) =>
        value && name == Value && objectName == Name && fsm == Fsm && state == Waits;
}
