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

    /// <summary>The effect info for a sphere of this kind.</summary>
    internal static byte[] Info(byte kind) => [kind];

    /// <summary>Not inlined: the catch_sphere check's twin skips it (no sphere sent, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsToCopies() => true;

    /// <summary>The kind of sphere an object of this name is: 0 none, 1 the small one, 2 the large one.</summary>
    internal static byte Kind(string? name) =>
        name == null ? (byte) 0 : name.StartsWith(Large) ? (byte) 2 : name.StartsWith(Small) ? (byte) 1 : (byte) 0;

    /// <summary>The kind an effect info holds, 0 for a wrong one.</summary>
    internal static byte Read(byte[]? info) => info is [1 or 2] ? info[0] : (byte) 0;
}
