using System.Runtime.CompilerServices;

namespace SSMP.Util;

/// <summary>(coop) The version of the game this copy of the mod runs in, as its main menu shows it.</summary>
internal static class GameVersion {
    /// <summary>
    /// Read from the running game: written as Constants.GAME_VERSION, the compiler would put in the version it was
    /// built against. Null when this game has none.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    internal static string? Own() => typeof(Constants).GetField("GAME_VERSION")?.GetRawConstantValue() as string;
}
