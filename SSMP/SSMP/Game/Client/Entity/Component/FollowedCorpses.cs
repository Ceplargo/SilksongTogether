using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) The corpses that follow the scene host's until they are switched off, through their enemy's thrown component. A
/// Dock Bomber's rolls on after it lands, by each game's own physics, and its gas went off where it stopped, 0.6 to 1.2
/// units from the host's. (0.7.2) The Brood Mother's small flies' flies on for a second and then bursts, with a hit box:
/// both games start it in one place at one speed, but each bounced it off the walls and the ceiling itself, and the two
/// bursts came up to 11.5 units apart. Unity-free, so it is tested without the game.
/// </summary>
internal static class FollowedCorpses {
    /// <summary>Whether a corpse of this name follows the scene host's.</summary>
    public static bool Has(string corpse) => corpse.Replace("(Clone)", "").Trim() is "Corpse Dock Bomber" or "Corpse Slab Fly BabyExploder" ||
                                             Ends(corpse);

    /// <summary>
    /// (0.7.4, NOTES 4133) The two corpses named like their enemy that end its story themselves: the Watcher at the Edge's
    /// drops the Grey Memento, Tormented Trobbio's says his farewell, ends the wish, gives the item and frees the camera.
    /// A copy dropped them (Entity.KeepsCorpse), so the other players saw neither body nor item. Each game's faces its own
    /// player and is thrown that way, so they follow the scene host's: else one can land and the other fall into the pit.
    /// </summary>
    public static bool Ends(string corpse) =>
        corpse.Replace("(Clone)", "").Trim() is "Corpse Coral Warrior Grey" or "Corpse Tormented Trobbio" && KeepsEnds();

    /// <summary>
    /// (0.7.4, NOTES 4133) Whether such a corpse is held where the scene host's last lay: its speed there is none. The
    /// follow predicts a fall for any body with gravity, so the Watcher's bobbed 0.3 units in the other games as it lay,
    /// and pushed the memento under it through the floor in 2 s.
    /// </summary>
    public static bool LiesStill(string corpse, float vx, float vy) =>
        Ends(corpse) && vx * vx + vy * vy < ThrownPrediction.Stopped * ThrownPrediction.Stopped;

    /// <summary>
    /// (0.7.4, NOTES 4133) Whether Tormented Trobbio's body is on its own from here: he has landed (the
    /// state's name says more than it does: nobody can talk to him there). What follows holds each game's own player: given the scene host's states, the other player's last words closed as
    /// the host's did, and the state that gives the inventory back was passed over.
    /// </summary>
    public static bool GoesAlone(string corpse, string state) =>
        corpse.StartsWith("Corpse Tormented Trobbio", StringComparison.Ordinal) && state == "Interactable";

    /// <summary>The switch the twin skips: a copy drops both, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsEnds() => true;

    /// <summary>
    /// (0.7.4, NOTES 4133) Whether a copy of this enemy gets its corpse as it is made: a Coral Big Jellyfish's lets five
    /// Coral Swimmers out, each an entity of its own. A copy of one still asleep made itself a new corpse as it woke, after
    /// the copy's own entities had been taken out of it, so the other player had five more that nobody else saw.
    /// </summary>
    public static bool LetsEnemiesOut(string enemy) =>
        enemy.StartsWith("Coral Big Jellyfish", StringComparison.Ordinal) && TakesThemOut();

    /// <summary>The switch the probe's red skips.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesThemOut() => true;

    /// <summary>Whether an enemy needs a thrown component for its corpse alone: it spawns nothing itself.</summary>
    public static bool NeedsThrown(string enemy) => enemy.StartsWith("Slab Fly Small Fresh") ||
                                                    enemy.StartsWith("Bay Pirate Bomber") ||
                                                    enemy.StartsWith("Coral Warrior Grey");

    /// <summary>
    /// (0.7.3) The piece of a corpse that follows the scene host's, by its path under the corpse, or null. A dead pirate
    /// Cannon's cannon and a Bomber's cannonball fly off as the corpse lands and blow up about 3 s later, with a hit box.
    /// Each game drew their speed and angle itself: 39 recorded blasts lay 0.2 to 28.6 units apart.
    /// </summary>
    public static string? PieceOf(string corpse) =>
        corpse.StartsWith("Corpse Bay Pirate Cannon", StringComparison.Ordinal) && FollowsPieces() ? "Chunks/Cannon" :
        corpse.StartsWith("Corpse Bay Pirate Bomber", StringComparison.Ordinal) && FollowsPieces() ? "Chunks/Cannonball" : null;

    /// <summary>(0.7.3) A piece's path (PieceOf) under the parts the corpse throws (its first step).</summary>
    public static string InParts(string piece) => piece.Substring(piece.IndexOf('/') + 1);

    /// <summary>(0.7.3) Whether a followed object of this name is such a piece.</summary>
    public static bool IsPiece(string name) => name is "Cannon" or "Cannonball";

    /// <summary>(0.7.3) The state in which a piece has blown up; it lies there unseen until the room goes.</summary>
    public const string Blown = "Explode";

    /// <summary>(0.7.3) How long a blown piece is still sent, so its blast ends in every game first.</summary>
    public const float BlownS = 2f;

    /// <summary>(0.7.3) The switch the twin skips: each game throws its own piece, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsPieces() => true;
}
