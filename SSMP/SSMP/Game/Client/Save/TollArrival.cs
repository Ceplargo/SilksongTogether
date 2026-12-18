namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.4.1) A Bellway toll another player paid opens this game's station too, as the payer's game plays it. The
/// toll's PlayerData bool (the toll machine's "Pickup PlayerData Bool", UnlockedBoneforestEastStation in Bellway_03) is
/// shared, but the machine's Unlock Behaviour reads it only as the room loads (Inert's test, then Map Up). In the other
/// game the machine stayed in Inert and its bellway_floor_gate shut until that player left the room (Task 14's main
/// pass, Bellway_03's bell row in four orders; probe_bellway_gate, NOTES 619). This part is kept free of Unity types so
/// it can be tested without the game; the hook is in TollArrival.Hook.cs.
/// </summary>
internal static partial class TollArrival {
    /// <summary>The toll machine's FSM.</summary>
    public const string Fsm = "Unlock Behaviour";

    /// <summary>
    /// The variables a toll machine's value can be named by: a Bellway station's "Pickup PlayerData Bool", and (0.5 World
    /// B, 5b) a Ventrica tube's "Unlocked PD Bool" (Arborium_Tube's UnlockedArboriumTube: the payer's tube unlocked and
    /// its machine went away, the other game's machine stayed in Inert and its tube locked, in both entry orders).
    /// </summary>
    public static readonly string[] Variables = ["Pickup PlayerData Bool", "Unlocked PD Bool"];

    /// <summary>
    /// The state a machine with that value variable starts its paid sequence at here, or null. A station's Sequence
    /// Animation (after the payer's Return Control); a tube's After Retract Pause, then Stop's UNLOCK to the City Travel
    /// Tube and the machine off (Retract Animation before it sets the value and ends the payer's dialogue, the payer's).
    /// </summary>
    public static string? StartOf(string variable) => variable switch {
        "Pickup PlayerData Bool" => "Sequence Animation",
        "Unlocked PD Bool" => "After Retract Pause",
        _ => null
    };

    /// <summary>
    /// (0.7) Whether a value arriving from another player is worth looking for a toll machine: it arrived set, and it is
    /// named as every toll's value is (UnlockedBoneforestEastStation, UnlockedArboriumTube). The look walks every
    /// PlayMakerFSM the game holds, about 5 ms; a rejoin in a loaded room sends about 1000 bools, and each one looked
    /// held the friend's game 8 to 9 s (the friend's 9 s freeze in wish_message, NOTES 1500).
    /// </summary>
    public static bool Scans(string name, bool value) => value && name.StartsWith("Unlocked", System.StringComparison.Ordinal);

    /// <summary>
    /// Whether a value arriving from another player plays this machine's paid sequence here: it arrived set, it is the
    /// machine's own value, and the machine still waits in Inert. A room loaded with the toll paid (Map Up), a machine
    /// already playing it, or this player's own prompt (Prompt) are left alone.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Plays(bool value, string name, string? machineValue, string? state) =>
        value && name == machineValue && state == "Inert";

    /// <summary>
    /// (0.7, known-differences row 98) Whether a value arriving from another player closes this player's own yes/no box
    /// at the machine (its Prompt): left open, they could answer yes and pay a second time. Answered no, the machine goes
    /// back to Inert, whose test of the value now set opens the station (Map Up), as a room loaded paid does.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ClosesPrompt(bool value, string name, string? machineValue, string? state) =>
        value && name == machineValue && state == "Prompt";
}
