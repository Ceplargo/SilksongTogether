namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.1 hits, NOTES 2992) Unity-free: a needle that parries an enemy's blade (DamageHero.NailClash: the clang,
/// the flash and the shake), sent by the parrying player's game with the blade's and the flash's places and shown in the
/// other games (NeedleParryEffect). A copied swing never parries there (DamageAnimationEffect's doesNotParry), since the
/// game's parry pushes, frees and stops the local hero, so only the parrying player heard and saw it.
/// </summary>
internal static class NeedleParry {
    /// <summary>The effect info for a clang at (x, y) with its flash at (flashX, flashY), the small one or not.</summary>
    internal static byte[] Info(float x, float y, float flashX, float flashY, bool small) {
        var info = new byte[17];
        System.BitConverter.GetBytes(x).CopyTo(info, 0);
        System.BitConverter.GetBytes(y).CopyTo(info, 4);
        System.BitConverter.GetBytes(flashX).CopyTo(info, 8);
        System.BitConverter.GetBytes(flashY).CopyTo(info, 12);
        info[16] = (byte) (small ? 1 : 0);
        return info;
    }

    /// <summary>What an effect info holds, or null for a wrong one.</summary>
    internal static (float x, float y, float flashX, float flashY, bool small)? Read(byte[]? info) =>
        info is { Length: 17 }
            ? (System.BitConverter.ToSingle(info, 0), System.BitConverter.ToSingle(info, 4),
                System.BitConverter.ToSingle(info, 8), System.BitConverter.ToSingle(info, 12), info[16] != 0)
            : null;

    /// <summary>Where the game puts the flash, from the needle or tool that parried (DamageHero.NailClash).</summary>
    internal static (float x, float y) Flash(float direction, float facing, bool needle) =>
        !needle ? (0f, 0f)
        : direction < 45f ? (1.5f, 0f)
        : direction < 135f ? (0f, 1.5f)
        : direction < 225f ? (-1.5f, 0f)
        : direction < 360f ? (-1.5f * facing, -1f)
        : (0f, 0f);

    /// <summary>Not inlined: the needle_parry check's twin skips it (only the parrying player hears it, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ShowsAtOthers() => true;
}
