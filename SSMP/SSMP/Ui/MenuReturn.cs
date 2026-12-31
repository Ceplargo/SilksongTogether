using System.Collections;
using System.Runtime.CompilerServices;

namespace SSMP.Ui;

/// <summary>
/// (coop, 0.7.3) The game's return to the menu loads the quit room behind a 2.5 s fade. A friend whose host quit, or
/// whose connection went, has no pause menu open, so its hero moves on in that time, and a door it reached queued a room
/// behind the quit room: only the GameManager would have let that room in, the quit room destroys it, and the menu's own
/// load then waited for good on a black screen. So a door loads nothing from the moment the quit room is asked for.
/// </summary>
internal static class MenuReturn {
    /// <summary>The GameManager on its way to the menu: another one, the next session's, is never held.</summary>
    private static object? _leaving;

    /// <summary>Whether a door is refused during the return.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // quit_doors' twin switches it off with a patch (it then reads false)
    public static bool StopsDoors() => true;

    /// <summary>(0.7.4) Whether the game goes on to the menu by itself from this room, without its Quit to Menu: the end
    /// of a Steel Soul run, or an ending's credits (Lost Lace's scroll).</summary>
    public static bool IsGamesEnd(string scene) => scene is "PermaDeath" or "End_Credits" or "End_Credits_Scroll";

    /// <summary>The save is done and the quit room is asked for next.</summary>
    public static void Begin(object game) => _leaving = game;

    /// <summary>Whether this game is on its way to the menu.</summary>
    public static bool Leaving(object game) => ReferenceEquals(_leaving, game);

    /// <summary>The game's own return, step by step. Its doors open again if it ends with the player still in the game
    /// (a failed save, an error).</summary>
    public static IEnumerator Track(object game, IEnumerator back) {
        try {
            while (back.MoveNext()) yield return back.Current;
        } finally {
            if (Leaving(game)) _leaving = null;
        }
    }
}
