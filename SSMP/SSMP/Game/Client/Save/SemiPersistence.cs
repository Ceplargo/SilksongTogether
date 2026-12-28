using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.3.21) A scene bool's or int's save value travels in one byte (0.7.3: a number that does not fit, in four);
/// one more byte says the game's item is
/// semi-persistent (a killed Pilgrim: the game resets those at a death or a bench rest and never writes them to the save
/// file) or that one game reset it (every game and the server drop it then). Unity-free, so it is tested without the game.
/// </summary>
internal static class SemiPersistence {
    public const byte Plain = 0;
    public const byte Semi = 1;
    public const byte Reset = 2;

    public static byte[] Encode(int value, bool semi) => Pack(value, semi ? Semi : Plain);

    public static byte[] ResetOf(int value) => Pack(value, Reset);

    public static byte KindOf(byte[] encoded) =>
        encoded.Length switch { 2 => encoded[1], > 4 => encoded[4], _ => Plain } is var kind and (Semi or Reset) ? kind : Plain;

    public static byte[] Normalize(int value, byte[] raw) => Pack(value, KindOf(raw));

    /// <summary>The number sent, or kept in the mod's save (four bytes, no kind). -1 travels as 255 in one byte, and the
    /// save files of 0.7.2 and before hold it as 255 too.</summary>
    public static int IntOf(byte[] encoded) {
        var value = encoded.Length < 4 ? encoded[0] : BitConverter.ToInt32(encoded, 0);
        return value == 255 && encoded.Length < 5 ? -1 : value;
    }

    private static byte[] Pack(int value, byte kind) =>
        value is < -1 or >= 255 && SendsWhole() ? [..BitConverter.GetBytes(value), kind]
        : kind == Plain ? [(byte) value] : [(byte) value, kind];

    /// <summary>(0.7.3) Whether a number over 254 travels whole (Bay_02's rosary piles: 13 bits, the friend got the lowest
    /// 8). Not inlined: whole_numbers' twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsWhole() => true;

    /// <summary>Whether semi-persistent values are kept as the game alone keeps them. Not inlined: semi_saves's twin
    /// skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool AsAlone() => true;

    /// <summary>(0.3.21) Whether this game holds an enemy's saved bool back at the kill: an id two or more enemies of the
    /// room share (Bone_04's two Pilgrim 01s). Alone, killing one saves it dead and leaving the room saves it alive
    /// again (the live one's save), so the id's value is known only when the room is saved (<see cref="SendsLeave"/>);
    /// the kill's death, sent and kept on both, left the friend's game saving it dead, and a re-entry with the friend
    /// first showed neither (probe_shared_id, 2026-11-10; the project's ruling D, 20:23).</summary>
    public static bool HoldsKill(int enemiesWithId) => enemiesWithId > 1 && SharedIdsAsAlone();

    /// <summary>(0.3.21) Whether the room's scene host sends a held id's value as its game saves the room (leaving it):
    /// only a death (both killed). A False is never sent, so each game's own save keeps one killed alive again.</summary>
    public static bool SendsLeave(int enemiesWithId, bool stored, bool sceneHost) =>
        stored && sceneHost && HoldsKill(enemiesWithId);

    /// <summary>Not inlined: shared_ids' twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SharedIdsAsAlone() => true;
}
