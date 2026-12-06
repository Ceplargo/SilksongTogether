using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.5.1 enemies A) A game leaving its room sends no "inactive" for the room's enemies, from
/// GameManager.UnloadingLevel until the scene change clears them. As the scene host's game left Arborium_04, the
/// game's pool took back its Enemy Respawner's 8 pooled enemies (ObjectPool.RecycleProcess: SetActive(false)), and
/// that "inactive" reached the friend who stayed, just before the room was handed over: the friend's game took over
/// hidden enemies, gone for both players (the takeover pass; NOTES 946).
/// </summary>
internal static class LeaveWindow {
    private static float? _since;

    /// <summary>Whether this game is leaving its room.</summary>
    public static bool Leaving => _since != null;

    /// <summary>The leave starts at now (real seconds since startup); a second call keeps the first time.</summary>
    public static void Begin(float now) => _since ??= now;

    /// <summary>The leave ends; the seconds it lasted, or null when none had started.</summary>
    public static float? End(float now) {
        var since = _since;
        _since = null;
        return now - since;
    }

    /// <summary>Whether an entity's "inactive" goes out now.</summary>
    public static bool SendsInactive() => !Leaving || !MutesInactive();

    /// <summary>
    /// The switch (CoopQA skip; the takeover sweep's Arborium_04 twin): false sends "inactive" while leaving, as before.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool MutesInactive() => true;
}
