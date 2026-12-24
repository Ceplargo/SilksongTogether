using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 looks, C10) Unity-free: the thread sphere over a caught player. A multi-hit catch (the Crypt Worm's chomp,
/// Moorwing's slash, the Widow's charge) sends MULTI WOUND to the caught hero in its own game, whose Roar and Wound
/// States spawn "Thread Sphere Slash" at the hero every 0.05 s (Multihit) and "Thread Sphere Slash Large" once (First
/// Lag Hit); the Phantom's Stabbing spawns the same sphere at the hero she stabs. SSMP's copy of a player runs no FSM,
/// so the other players saw no sphere (Crawl_07, NOTES 468). The caught player's game sends each sphere it spawns at its
/// own hero (CatchSphere), and the other games spawn the same one at that player's copy. Look only: a sphere has no
/// collider and no damager.
/// </summary>
internal static class CatchSpheres {
    /// <summary>The spheres' pool prefab names; a spawned one's name has "(Clone)" after it.</summary>
    public const string Small = "Thread Sphere Slash", Large = "Thread Sphere Slash Large";

    /// <summary>Raised when this game spawned a sphere of this kind at its own hero.</summary>
    public static event System.Action<byte>? HeroSphere;

    /// <summary>Tells the handlers this game spawned a sphere of this kind at its own hero.</summary>
    public static void Spawned(byte kind) => HeroSphere?.Invoke(kind);

    /// <summary>The effect info for a sphere of this kind, with its number (0.7 looks: its repeats carry the same one).</summary>
    internal static byte[] Info(byte kind, ushort number) => [kind, (byte) number, (byte) (number >> 8)];

    /// <summary>(0.7 looks, C10) Not inlined: the lost_sphere check's twin skips it, which gives false: each sphere goes
    /// in one send, as before, so a lost one stays lost (SphereRepeats).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool RepeatsSpheres() => true;

    /// <summary>Not inlined: the catch_sphere check's twin skips it (no sphere sent, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsToCopies() => true;

    /// <summary>The kind of sphere an object of this name is: 0 none, 1 the small one, 2 the large one.</summary>
    internal static byte Kind(string? name) =>
        name == null ? (byte) 0 : name.StartsWith(Large) ? (byte) 2 : name.StartsWith(Small) ? (byte) 1 : (byte) 0;

    /// <summary>The kind an effect info holds, 0 for a wrong one.</summary>
    internal static byte Read(byte[]? info) => info is [1 or 2] or [1 or 2, _, _] ? info[0] : (byte) 0;

    /// <summary>(0.7 looks, C10) The spheres a game showed at each player's copy: each number once, so its repeats
    /// (SphereRepeats) never show it twice. A number is kept <see cref="KeepS"/> seconds: a game that joins again
    /// numbers from 1 again. Unity-free.</summary>
    internal sealed class Seen {
        /// <summary>How long a shown number is kept: its repeats come within a few sends, under 0.1 s.</summary>
        public const double KeepS = 5.0;

        private readonly Dictionary<(int player, ushort number), double> _at = new();

        /// <summary>Whether this copy's sphere of this number is new at now (seconds), and so is shown; an info with no
        /// number is always new.</summary>
        public bool First(int player, ushort? number, double now) {
            if (number == null) return true;
            if (_at.Count > 512) {
                foreach (var key in _at.Where(p => now - p.Value >= KeepS).Select(p => p.Key).ToList()) _at.Remove(key);
            }

            if (_at.TryGetValue((player, number.Value), out var at) && now - at < KeepS) return false;
            _at[(player, number.Value)] = now;
            return true;
        }
    }

    /// <summary>(0.7 looks, C10) The number an effect info holds, null for an unnumbered one.</summary>
    internal static ushort? Number(byte[]? info) => info is [1 or 2, var lo, var hi] ? (ushort) (lo | hi << 8) : null;
}
