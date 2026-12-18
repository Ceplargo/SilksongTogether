namespace BossRule;

/// <summary>
/// (coop, 0.7 sounds A, NOTES 2028) The Conchflies' attack director (Coral_11's Boss Scene, its Boss AI FSM) runs in the
/// scene host's game alone (StateEchoRule), so a following game's sits in Dormant. A game that takes the room over mid-fight
/// had it start the fight over: the first Driller to reach Away sends it START, and Start Pause (0.5 s) goes on to Double
/// V, which sent ATTACK VL to Driller A mid-Stomp Aim; A's sideways speed from Stomp Aim carried it under the floor and
/// out past the arena's wall, its Fly U never passed Drill Roof Y, its Ready stayed False and Boss AI waited in Wait For
/// Ready for good (7 in about 140 runs at lag 50; probe_driller_body). The game alone never sends a new attack before
/// both Drillers are Ready (Idle Pause, then Wait For Ready). So a takeover while the fight is on (Boss Scene's Control
/// in Battle Start) and the director still Dormant, or in Start Pause already (SSMP gives the Drillers back in the
/// takeover's own frame, and one entering Away sends START at once: run 2026-12-10_124929), arms a hold: its first Start Pause goes to Wait For Ready instead,
/// and it waits for both Drillers to finish their moves, as the old scene host's did. Unity-free, so it is tested
/// without the game.
/// </summary>
internal static class DirectorRule {
    public const string Object = "Boss Scene", Fsm = "Boss AI", Control = "Control";
    public const string Fight = "Battle Start", Asleep = "Dormant", From = "Start Pause", To = "Wait For Ready";

    /// <summary>Whether a takeover arms the hold: the room's fight on (Control) and this game's director not past its
    /// start-over's pause.</summary>
    public static bool Arms(string? control, string? director) => control == Fight && director is Asleep or From;

    /// <summary>The state the armed director goes to instead of state; null: it runs on (and the hold ends unless it is
    /// still asleep).</summary>
    public static string? Held(string? state) => state == From ? To : null;
}
