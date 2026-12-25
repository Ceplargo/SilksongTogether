using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;

namespace SSMP.Networking;

/// <summary>
/// (coop) Unity-free: the invite code of a game hosted in a Steam lobby. It holds the lobby's own number, so the
/// friend's game finds the lobby with nothing but Steam, and a secret made new for each hosting, which the host asks
/// for at the join: a search can list the lobby, never the secret. 13 characters: 32 bits of the lobby's number (the
/// rest is the same for every lobby), 28 of the secret, and a check character.
/// </summary>
internal static class InviteCode {
    /// <summary>
    /// The add-on list's entry that carries the secret in the join message, as <see cref="JoinVersions.Game"/>'s.
    /// </summary>
    internal const string Entry = "InviteCode";

    /// <summary>No I, L, O or U: the first three are read as the 1 and 0 they look like.</summary>
    private const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>A lobby's upper 32 bits: the public universe, a chat, of the matchmaking lobby kind.</summary>
    private const ulong LobbyKind = 0x0186_0000;

    private const int SecretBits = 28;
    private const int Length = 13;

    /// <summary>A new secret, as text: at most 9 digits, an add-on version holds 10.</summary>
    internal static string NewSecret() {
        var bytes = new byte[4];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(bytes);
        return (BitConverter.ToUInt32(bytes, 0) >> (32 - SecretBits)).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The code for a lobby and its secret, in groups; null for a lobby number of another kind.</summary>
    internal static string? Make(ulong lobby, string secret) {
        if (lobby >> 32 != LobbyKind) {
            return null;
        }

        var bits = (lobby & uint.MaxValue) << SecretBits | uint.Parse(secret, CultureInfo.InvariantCulture);
        var code = string.Concat(Enumerable.Range(1, Length - 1).Select(i => Letters[(int) (bits >> 60 - 5 * i & 31)]));
        code += Letters[Check(code)];
        return $"{code.Substring(0, 4)}-{code.Substring(4, 4)}-{code.Substring(8)}";
    }

    /// <summary>
    /// Reads a typed or pasted code: case, spaces and dashes don't matter.
    /// </summary>
    /// <returns>False if it is no code, or has a wrong character or two neighbours swapped.</returns>
    internal static bool TryRead(string typed, out ulong lobby, out string secret) {
        lobby = 0;
        secret = "";
        var code = string.Concat(typed.ToUpperInvariant().Where(c => c != '-' && !char.IsWhiteSpace(c)))
            .Replace('O', '0').Replace('I', '1').Replace('L', '1');
        if (code.Length != Length || code.Any(c => Letters.IndexOf(c) < 0) ||
            Letters[Check(code.Substring(0, Length - 1))] != code[Length - 1]) {
            return false;
        }

        var bits = code.Take(Length - 1).Aggregate(0UL, (sum, c) => sum << 5 | (uint) Letters.IndexOf(c));
        lobby = LobbyKind << 32 | bits >> SecretBits;
        secret = (bits & (1UL << SecretBits) - 1).ToString(CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>
    /// The check character's place: each character's 5 bits times another power of two in the field of 32 elements
    /// (x^5 + x^2 + 1), so any one wrong character and any two swapped ones change it.
    /// </summary>
    private static int Check(string code) => code.Aggregate(0, (sum, c) => {
        sum = (sum ^ Letters.IndexOf(c)) << 1;
        return sum > 31 ? sum ^ 0b100101 : sum;
    });

    /// <summary>
    /// The line for a joining player the host refuses for want of its code; null to let them in.
    /// </summary>
    /// <param name="wanted">The hosting's secret; null for one without a code.</param>
    /// <param name="given">The secret the joining player sent; null for none.</param>
    /// <param name="needsCode">Whether this player needs one: a Steam friend, who came by an invite, doesn't.</param>
    internal static string? Refusal(string? wanted, string? given, Func<bool> needsCode) =>
        wanted == null || given == wanted || !needsCode()
            ? null
            : given == null
                ? "this game needs its invite code. Ask the host for it."
                : "that code isn't this game's any more. Ask the host for the new one.";
}
