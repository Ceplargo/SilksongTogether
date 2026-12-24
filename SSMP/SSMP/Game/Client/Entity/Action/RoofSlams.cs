using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7) The Conchflies' roof slam dust: each Pt Slam (Pt Slam, L, R, Floor) is a room object whose FSM plays its
/// children's particles on a register event the Drillers' Impact and Emerge states send (SendEventToRegister). SSMP
/// sent only its stage events, so only the scene host's game showed the dust (the boss pages' Particles column: 4 to
/// 6 of 26 never shown in the friend's game). Nothing else listens for these four (probe_roar_slam, Coral_11), so the
/// other games get them too. Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class RoofSlams {
    private static readonly HashSet<string> Events = ["ROOF SLAM", "ROOF SLAM L", "ROOF SLAM R", "ROOF SLAM FLOOR"];

    /// <summary>Whether a SendEventToRegister of this event goes to the other games.</summary>
    internal static bool Sends(string eventName) => eventName != null && Events.Contains(eventName) && SendsToCopies();

    /// <summary>Not inlined: roof_slam_dust's twin skips it, which gives false: the events stay the scene host's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SendsToCopies() => true;
}
