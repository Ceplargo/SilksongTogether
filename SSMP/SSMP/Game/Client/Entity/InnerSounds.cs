using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (0.7.3) The pirates of a ship's mess hall rest, and jump into the battle, by scripts that their own machine's states run
/// (RunFSM). SSMP hooked no action of such an inner script, so no other game heard the Hookshot's and the Crab's blade or
/// the Cannon's dash as they jumped in (Bay_Ship_06: 28 of 28 missing over all its rows). Those sounds are now sent as the
/// machine's own are, under a state number no machine reaches (the pirates' longest has 146). Unity-free.
/// </summary>
internal static class InnerSounds {
    /// <summary>The state number that names an inner script's sound: the action number is then its place among them.</summary>
    public const byte State = byte.MaxValue;

    /// <summary>Whether the inner script a state runs has its sounds sent.</summary>
    public static bool Sends(string? state) => state is "Messhall" or "Messhall Enter" && SendsThem();

    /// <summary>Not inlined: a probe skips it, and those sounds stay the scene host's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsThem() => true;
}
