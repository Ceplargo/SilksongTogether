using System.Linq;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 looks, C10) Unity-free: a hero held inside a boss's attack. Lace's Cross Slash, catching a hero in that
/// hero's own game, goes into Register Hit (its Multihit FSM, sent MULTIHIT by its hero damager's Multihitter): it turns on its
/// child "Hornet Hit", whose "Hornet Wound" plays the held hero's Wound clip, and hides the hero. SSMP sends none of that
/// FSM, so the other players saw the caught player's copy and no Wound (NOTES 1466, the project's ruling: the
/// other players see it; the flash and shakes stay the hit player's own, C8). The caught game sends the attack object's
/// name (HeroHeld), and the other games turn on the same child of their own active object of that name nearest the
/// copy, until that object goes.
/// </summary>
internal static class HeldHero {
    /// <summary>The attack's child that shows the held hero.</summary>
    public const string Child = "Hornet Hit";

    /// <summary>Raised when this game's hero was caught by the attack object of this name.</summary>
    public static event System.Action<string>? Caught;

    /// <summary>Tells the handlers this game's hero was caught by the attack object of this name.</summary>
    public static void Held(string name) => Caught?.Invoke(name);

    /// <summary>Not inlined: the held_wound check's twin skips it (no Wound at a copy, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsToCopies() => true;

    /// <summary>The effect info for the attack object of this name (UTF-8, at most 64 bytes).</summary>
    internal static byte[] Info(string name) {
        var bytes = System.Text.Encoding.UTF8.GetBytes(name);
        return bytes.Length is > 0 and <= 64 ? bytes : [];
    }

    /// <summary>The attack object's name an effect info holds, or null for a wrong one.</summary>
    internal static string? Read(byte[]? info) =>
        info is { Length: > 0 and <= 64 } ? System.Text.Encoding.UTF8.GetString(info) : null;

    /// <summary>(0.7 looks, NOTES 2206) How long after its first send a catch is sent once more: the catch rides
    /// PlayerUpdate's animation data, which is not reliable, so a lost datagram lost the catch for good (sweep B, Lace
    /// friend first at lag 50: no Wound on the other screen, the relay's drop 1.4 ms after the catch). Past a slow tick
    /// (50 ms), so the second rides another datagram; well inside the slash, which holds a caught hero about 0.75 s.
    /// A second turn-on of a held child that is on does nothing (HeroHeld.Play).</summary>
    public const float AgainS = 0.1f;

    /// <summary>The catches this game sent, each due once more <see cref="AgainS"/> after it.</summary>
    internal sealed class Repeats {
        private readonly System.Collections.Generic.List<(string Name, float Due)> _due = [];

        /// <summary>A catch sent now.</summary>
        public void Sent(string name, float now) => _due.Add((name, now + AgainS));

        /// <summary>The catches due again at now, each once.</summary>
        public System.Collections.Generic.List<string> Due(float now) {
            var due = _due.Where(d => d.Due <= now).Select(d => d.Name).ToList();
            _due.RemoveAll(d => d.Due <= now);
            return due;
        }
    }
}
