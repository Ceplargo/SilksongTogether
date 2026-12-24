using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (0.7.1 sounds B) A Farmer Centipede digs in and out by a script of its own that its Dig Teleport, Dig Home and Ambush
/// Dig states run (RunFSM). SSMP hooks no action of such an inner script, so the other games never heard it burrow or come
/// up, the sound that warns of its attack (NOTES 3242). The scene host's game starts each sound with its clip, in the same
/// frame, and the copy gets that clip: it then plays its own inner script's sound. Nothing new is sent. Unity-free.
/// </summary>
internal static class DigSounds {
    /// <summary>Whether a copy plays its dig's sound as this clip starts; before is the clip it showed until then. The same
    /// clip again is a repeat (a scene host change sends the current one): a dig in and a dig out always take turns.</summary>
    public static bool Plays(EntityType type, string? clip, string? before) =>
        type == EntityType.ThreadRaker && clip is "Dig In" or "Dig Out" && clip != before && PlaysDigs();

    /// <summary>Not inlined: the twin, Greymoor_20c's row with --skip, skips it (it then gives false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlaysDigs() => true;
}
