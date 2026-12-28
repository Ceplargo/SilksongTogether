namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) The Blue Angel's lenses and beams, stage objects whose own FSMs aim at their Hero variable: the hero of
/// the game that runs the room, whoever was nearer to her. In the scene host's game they go for the player her own actions
/// go for (ThrownComponent.AimsStage). Unity-free, so it is tested without the game.
/// </summary>
internal static class StageAims {
    /// <summary>The variable those FSMs aim by.</summary>
    public const string Variable = "Hero";

    /// <summary>Whether a followed stage object of this name aims by itself.</summary>
    public static bool Has(string name) => name.StartsWith("Angel_Lense_Grab") || name.StartsWith("RapidShot ");

    /// <summary>A state that aims. Not a beam's Multihit Effects: those play on the hero it hit, in that hero's own game.</summary>
    public static bool Aims(string state) => state is "Init Aim" or "Firing" or "Grabber" || state.StartsWith("Grabber Pos");

    /// <summary>A state before an attack, where the player is picked; the attack then keeps to that player, so a lens
    /// never leaps from one to the other.</summary>
    public static bool Picks(string state) => state is "" or "Init" or "Idle" or "Dormant" or "Pause";

    /// <summary>Not inlined: angel_aims' twin skips it, which gives false (this game's own hero, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool GoesForNearest() => true;
}
