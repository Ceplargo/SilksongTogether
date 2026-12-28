using System;
using System.Text.RegularExpressions;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3791) A Clam Goomba (Bay_Cave_05, Bay_Island_Clam) holds any player its charge meets. Its Control grabs
/// "Hero", in each game that game's own hero, and only the game running the room runs it: another player lost 2 masks to
/// the charge and was never held (NOTES 3698). The rules of ClamGrabs. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class ClamGrab {
    public const string Prefix = "ClamGrab:";

    /// <summary>The states whose sub-FSMs grab the hero (1 mask) and throw it (1 more), and the clam's parts.</summary>
    public const string First = "Grab Start", Throw = "Throw Hero", Point = "Grab Point", Mouth = "Suck Capture Collider";

    /// <summary>How long past its chew a hold lasts at most: the room's word and its clips come a delay late.</summary>
    private const float LateS = 1f;

    /// <summary>The rooms with goombas (every room dump with a Throw Hero If Grabbed state).</summary>
    public static bool HasClams(string? scene) => scene is "Bay_Cave_05" or "Bay_Island_Clam";

    /// <summary>The name a goomba and its copy share (no two in a room have one name), or null for anything else.</summary>
    public static string? Clam(string name) =>
        Regex.Match(name, @"^(Clam Goomba(?: \(\d+\))?)(?:\(Clone\))?$") is { Success: true } m ? m.Groups[1].Value : null;

    public static bool Holds(string? state) => state is First or "Grabbed" or "Chomp" or Throw;

    /// <summary>Whether the room's clam shows a hold another game told of. Wherever its charge has got to since; not one that
    /// holds its own game's hero, has swallowed a bomb or is dead.</summary>
    public static bool Shows(bool runsRoom, bool alive, string? state) =>
        runsRoom && alive && state != null && !Holds(state) &&
        state is not ("Grab Bomb" or "Grab Dust Bomb" or "Grab Lightning" or "Swallow Object" or "Throw Hero If Grabbed" or
            "Explode" or "Death" or "Ungrab Hero" or "Die");

    /// <summary>Whether a step of the hold acts on "Hero", or says one is held (its Death hurts that one): off in a hold that is
    /// only shown.</summary>
    public static bool ActsOnHero(string step) =>
        step is "SetPositionToObject2D" or "RunFSM" or "SetHeroSceneTransitionBlock" or "SetBoolValue";

    /// <summary>The clip of the hold, one for a clam with pearls and one without.</summary>
    public static bool Chews(string? clip) => clip != null && clip.StartsWith("Chomp Hornet", StringComparison.Ordinal);

    public enum Next { Holds, Throws, Frees }

    /// <summary>
    /// The held player's hold, each frame. It is thrown once the copy has chewed, or a while after it should have (the room's
    /// clam never showed it), or by the clam this game took over, whose body would hurt it. The clam gone, the hero down or leaving the room: free, with no second bite.
    /// </summary>
    public static Next Step(bool copyGone, bool takenOver, bool down, bool leaving, bool chewed, bool chews, float age, float chewS) =>
        down || leaving || copyGone && !takenOver ? Next.Frees
        : copyGone ? Next.Throws
        : (chewed && !chews) || age >= chewS + LateS ? Next.Throws
        : Next.Holds;
}
