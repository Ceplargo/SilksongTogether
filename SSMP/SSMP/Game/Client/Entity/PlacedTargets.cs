using System.Runtime.CompilerServices;
using SSMP.Networking.Packet;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.6 enemies A) Whether a SetPosition2d's place goes to the copies. SSMP replayed none: Lost Lace's Control
/// puts Boss Control's Slam Tendrils under her (Slam: GetPosition2d of herself into Pos X, then SetPosition2d), and the
/// friend's copy left them where they were, every damager of her ground slam up to 12.1 units from the host's (CS
/// Antic and Stomp Antic, 10 of 10 samples each; NOTES 1222). The scene host's game sends where the object ended up.
/// Not an entity (SSMP sends its place anyway), not the hero (each game's own), not an every-frame one (the copy has
/// no variables to follow it with; one place would freeze it). Unity-free, so it is tested without the game.
/// </summary>
internal static class PlacedTargets {
    /// <summary>Whether a SetPosition2d's place on this object is sent.</summary>
    public static bool Sends(bool everyFrame, bool isHero, bool inRegistry) =>
        !everyFrame && !isHero && !inRegistry && SendsPlaces2d();

    /// <summary>Not inlined: the Lost Lace row's twin skips it, which gives false (no place sent, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsPlaces2d() => true;

    /// <summary>
    /// (coop, 0.7.1 hits, NOTES 2836) Whether a copied SetPositionToObject2D puts the object on the copy's own target, as
    /// the action does, not at the scene host's place: when it hangs on that target. The copy eases to its place, so the
    /// host's place, taken in a frame the copy stood elsewhere, stayed as an offset from it: the Cogwork Dancers' blade
    /// ball, 0.5 too low in every catch (Catch puts the dancer at the centre, then 0.5 down, and the copy has only the
    /// first at once).
    /// </summary>
    public static bool OnOwnTarget(bool hangsOnTarget) => hangsOnTarget && PutsOnOwnTarget();

    /// <summary>Not inlined: the ball's twin skips it, which gives false (the scene host's place, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PutsOnOwnTarget() => true;

    /// <summary>
    /// (coop, 0.7.2) Whether a SetPosition in Self on an enemy's own object goes to the copies as a world place. Its
    /// local place is under the original's parent and a copy stands at the scene's root, so the copy took it as a world
    /// place: the Ant Trapper stood about 172 units off for a frame at each leap, her hurt box on. The scene host's game
    /// works it out, not the receiver from its own original's parent: a Bone Worm, a Pollywog or an Unravelled's spear
    /// leaves its parent in the scene host's game alone. Both ends must answer alike. An object without a copy of its own
    /// (a child, an effect) hangs on the copy as on the original and keeps the local place.
    /// </summary>
    public static bool AsWorld(bool self, bool ownObject, bool hasOwnCopy) =>
        self && ownObject && hasOwnCopy && SendsWorldPlace();

    /// <summary>Not inlined: hitbox_damage's twin +place skips it in both games, which gives false (the local place, as
    /// before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsWorldPlace() => true;

    /// <summary>
    /// Whether the copy's smoother is told that place too. It wasn't: it put the copy back at the last place sent for a
    /// frame, up to 23 units off, until the enemy's own place came. Not inlined: hitbox_damage's twin +back skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsWorldPlace() => true;
}

/// <summary>
/// (coop, 0.7.4) An enemy's last sent action, when that was a place (<see cref="PlacedTargets.Sends"/>): the same object
/// placed again right after it, in the same frame, takes over its data, so only the last place goes out. The Coral
/// Hunter's dodge tries up to 100 spots a frame with its Aiming Cursor, and an update holds 255 pieces: the rest, its
/// sickles' updates among them, was lost (NOTES 4084). Unity-free, so it is tested without the game.
/// </summary>
internal sealed class PlacedOnce {
    private object? _target;
    private int _frame;
    private Packet? _sent;

    /// <summary>Each action sent, with the object it places (null: it places none): whether it went over the last one's
    /// data and is not to be sent itself. <paramref name="waits"/>: what is sent now stays here until the frame's end
    /// (FrameSends); one that went out at once is not changed after.</summary>
    public bool GoesOver(object? target, int frame, bool waits, Packet data) {
        if (waits && target != null && ReferenceEquals(target, _target) && frame == _frame) {
            _sent!.Clear();
            _sent.Write(data.ToArray());
            return true;
        }

        (_target, _frame, _sent) = (waits ? target : null, frame, data);
        return false;
    }
}
