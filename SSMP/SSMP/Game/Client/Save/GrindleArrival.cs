namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.5) Grindle robs the chest here too once another player came upon him. Grindle (Song_17's Chest Scene/Grindle
/// Chest Thief, at the Citadel chest grindleChestLocation names) waits in Control's Wait for Approach for this game's own
/// hero to enter his Approach Range; Rummaging then sets grindleChestEncountered and sends his chest QUICK OPEN (open and
/// empty). In co-op the friend's hero was not near, so the friend's Grindle kept waiting, and the host's copied hit
/// opened the chest the normal way there: 25 rosaries and the chest saved opened in the friend's game alone
/// (probe_song17_chest, 5 of 5, NOTES 699). The value is shared but only set the field. This part is kept free of Unity
/// types so it can be tested without the game; the hook is in GrindleArrival.Hook.cs.
/// </summary>
internal static partial class GrindleArrival {
    /// <summary>The value Grindle's Rummaging sets.</summary>
    public const string Value = "grindleChestEncountered";

    /// <summary>Grindle's object, by how its name starts, and his FSM.</summary>
    public const string Name = "Grindle Chest Thief";

    public const string Fsm = "Control";

    /// <summary>The state he waits in, and the one his approach starts.</summary>
    public const string Waits = "Wait for Approach";

    public const string Start = "Rummaging";

    /// <summary>
    /// Whether a value arriving from another player starts this Grindle's rummage here: it arrived set, it is his value,
    /// and this is his FSM still waiting for an approach. A Grindle already rummaging or leaving, or gone (Already
    /// Opened), is left alone.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Plays(bool value, string name, string objectName, string fsm, string? state) =>
        value && name == Value && objectName.StartsWith(Name, System.StringComparison.Ordinal) && fsm == Fsm && state == Waits;
}
