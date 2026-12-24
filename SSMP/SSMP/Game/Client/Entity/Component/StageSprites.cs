using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 looks) A followed stage object shows the picture the scene host's picked. Each game's own FSM picks a
/// Bell Beast's falling bell's sprite at random as it drops (its Control's one-frame Drop: ArrayGetRandom from Sprites
/// into Sprite Crt, then SetSpriteRendererSprite), so a bell could be orange on one screen and grey on the other: 5 of
/// 10 bells drawn in both games (2026-12-21_031308-pair2, known differences row 33). The scene host's game sends its
/// pick's index in that array with each update, and the copy shows it. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class StageSprites {
    /// <summary>No pick: an object not listed, or a picture not in its array.</summary>
    public const byte None = byte.MaxValue;

    /// <summary>The starts of the names of the objects whose FSM picks their picture at random.</summary>
    private static readonly string[] Names = ["BoneBeast DropBell"];

    /// <summary>The FSM and its array variable the pick comes from.</summary>
    public const string Fsm = "Control", Array = "Sprites";

    /// <summary>Whether this object's picture is followed.</summary>
    public static bool Picks(string name) {
        foreach (var start in Names) {
            if (name.StartsWith(start, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>The index the scene host's game sends: its shown picture's place among the options, or None.</summary>
    public static byte Sent(string name, string?[] options, string? shown) {
        if (shown == null || !Picks(name)) return None;
        var index = System.Array.IndexOf(options, shown);
        return index < 0 || index >= None ? None : (byte) index;
    }

    /// <summary>The option the copy shows, or null to keep its own.</summary>
    public static int? Shown(string name, byte sent, int options) =>
        sent == None || sent >= options || !Picks(name) || !Follows() ? null : sent;

    /// <summary>A stage object's flags byte, in the update where its flip's bool was: bit 0 its flip, bit 1 a picture
    /// byte follows. An object with no pick sends 0 or 1, as before, so its update keeps its size.</summary>
    public static byte Flags(bool flipped, byte sent) => (byte) ((flipped ? 1 : 0) | (sent != None ? 2 : 0));

    public static bool IsFlipped(byte flags) => (flags & 1) != 0;

    public static bool HasPick(byte flags) => (flags & 2) != 0;

    /// <summary>The switch the twin skips: each game's own pick, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
