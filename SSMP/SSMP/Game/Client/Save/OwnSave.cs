using System;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.7.3) A friend who joins while playing a save of their own has it saved to its own slot first, as a quit to
/// the menu saves it: since 0.7.2.1 the slot is safe from the host's world, but it stayed as last saved. (0.7.4) One who
/// hosts that save stops hosting once it is written, and only then joins. One of these is made for a join and asked each
/// frame what comes next. No save, no join: the player stays in their own game, a host hosts on.
/// </summary>
internal sealed partial class OwnSave {
    /// <summary>How long a join waits for a moment the game allows a quit in (a cutscene, a room change, a death).</summary>
    internal const double MomentSeconds = 15;

    /// <summary>How long a join waits for the save once it has begun.</summary>
    internal const double SaveSeconds = 10;

    internal enum Step { Wait, Save, StopHosting, Join, Refuse }

    private readonly double _asked;
    private double? _begun;
    private bool? _saved;

    internal OwnSave(double now) => _asked = now;

    /// <summary>
    /// Whether the game holds a save of this player's own to write. After any join the slot is 0 until a save is loaded
    /// (SaveManager.LeavesOwnSlot), so the host's world, left by a drop or a kick, is never written.
    /// </summary>
    internal static bool Needed(bool inGame, int slot, bool connected) => inGame && slot > 0 && !connected;

    /// <summary>
    /// (0.7.4) Whether the game's save or restore point is skipped: it would put the host's game into a friend's own Saves
    /// folder. In the session, and after it on slot 0, where a join put the friend: the way to the menu after an ending or
    /// a quit saves once the session is left. The menu's own slots are 1 to 4. A game that hosts always saves.
    /// </summary>
    internal static bool Skips(bool hosting, bool connected, int slot) => !hosting && (connected || slot == 0);

    /// <summary>What a player whose join is called off is told.</summary>
    internal static string Refusal(bool hosting) => hosting
        ? "Your game could not be saved, so you did not join. You are still hosting."
        : "Your game could not be saved, so you did not join. Quit to the menu and join from there.";

    /// <summary>The game's answer to the save.</summary>
    internal void Answered(bool saved) => _saved = saved;

    /// <param name="now">The time in seconds.</param>
    /// <param name="atMenu">Whether the player has quit to the menu since, which saves by itself.</param>
    /// <param name="allowed">Whether the game would save at a quit now.</param>
    /// <param name="errorShown">Whether the game's own box for a failed save is open: it answers once that is closed.</param>
    /// <param name="writing">Whether another save is still being written.</param>
    /// <param name="hosting">Whether this player hosts: that ends once the save is written, and only then the join.</param>
    internal Step Next(
        double now, bool atMenu, bool allowed, bool errorShown, bool writing = false, bool hosting = false
    ) {
        if (_begun is not { } begun) {
            if (atMenu) return Joins(hosting);
            if (allowed) {
                _begun = now;
                return Step.Save;
            }

            return now - _asked >= MomentSeconds ? Step.Refuse : Step.Wait;
        }

        if (_saved == true && !writing) return Joins(hosting);
        return _saved == false || errorShown || now - begun >= SaveSeconds ? Step.Refuse : Step.Wait;
    }

    /// <summary>
    /// The join, but the hosting ends first: while it goes on the other host's values are not put on
    /// (SaveManager.SetSaveWithData) and the slot stays, so the other world's progress would go into this player's save.
    /// </summary>
    private static Step Joins(bool hosting) => hosting ? Step.StopHosting : Step.Join;
}

/// <summary>(0.7.4) The join that waits for the player's own game to be saved.</summary>
internal sealed class WaitingJoin {
    private Action? _join;

    /// <summary>Whether a join waits.</summary>
    internal bool Waits => _join != null;

    /// <summary>A join asked for: of two the later one. Whether it is the first, whose save then begins.</summary>
    internal bool Ask(Action join) {
        var first = !Waits;
        _join = join;
        return first;
    }

    /// <summary>The join to make now, or null; none waits after it.</summary>
    internal Action? Take() {
        var join = _join;
        _join = null;
        return join;
    }
}
