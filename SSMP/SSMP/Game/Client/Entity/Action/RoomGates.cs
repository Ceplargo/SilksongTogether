using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.1 World; NOTES 3044) A room's own sound FSM that a copied enemy's events set off and that drops an event
/// while it waits, decided by the scene host's game. Coral_27's Roar Drillers (FSM Audio Control) plays
/// coral_conch_driller_emerge on EMERGE and coral_conch_driller_enter_ground on IMPACT, each then a Wait of 0.2 s in
/// which a further event is dropped. Its four Roar drillers send them; in the other games their copies' events come
/// about 35 ms late, each by its own message, so which of them fell inside a wait was each game's own: the host's game
/// dropped one 3 ms inside its wait and played the sound once, the friend's took it and played it twice, 0.24 s apart
/// (2026-12-20_113838-sweep, the Solo Driller's watch). The scene host's game sends such an event on only when its own
/// gate took it, and the other games' gate is opened for each one that comes, so each game plays it as the host's did.
/// Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class RoomGates {
    /// <summary>The gate's object.</summary>
    public const string Object = "Roar Drillers";

    /// <summary>The gate's FSM.</summary>
    public const string Fsm = "Audio Control";

    /// <summary>The state in which it takes an event.</summary>
    public const string Open = "Idle";

    /// <summary>Whether an event's target object and FSM are such a gate.</summary>
    public static bool Gated(string? target, string? fsm) => target == Object && fsm == Fsm;

    /// <summary>
    /// Whether the scene host's gate dropped the event just sent to it: out of its open state, and in its wait since
    /// before this event (its Wait ran) or since an event it took this frame.
    /// </summary>
    public static bool Dropped(string? state, float waited, bool tookThisFrame) =>
        state != Open && (waited > 0f || tookThisFrame);

    /// <summary>Not inlined: roar_gate's twin skips it, which gives false: the host sends every event, dropped or not,
    /// and the other games' gate takes each, so they play a sound the host's dropped.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Filters() => true;
}
