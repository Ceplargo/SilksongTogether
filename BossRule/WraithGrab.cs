namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4418) Which grab box of a copy leaves this game's hero alone: a Wraith's (the Mist). The rule of
/// WraithGrabs. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class WraithGrab {
    /// <summary>The Wraith's child that is on while it charges, and that child's own FSM, which takes the hero.</summary>
    public const string Box = "Collider Charge", Takes = "Detect Grab";

    /// <summary>Whether this copy is a Wraith's: the maze's own ("Wraith(Clone)") and those it makes
    /// ("Wraith(Clone)(Clone)").</summary>
    public static bool Is(string copy) =>
        copy.Split('(')[0].Trim() == "Wraith";
}
