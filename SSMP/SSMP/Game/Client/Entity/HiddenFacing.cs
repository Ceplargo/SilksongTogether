using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.6 enemies B, Task 4; NOTES 972) In a game that does not run the room, an enemy's hidden original stands
/// where its copy is (Entity.Update) and faces as its copy does. A room object that reads a boss's facing by name (the
/// Coral King's Air and Uppercut Spears, GetScale and SendEventByScale) reads the hidden original, which kept its own
/// facing: the friend's hidden Coral King faced -1 from start to end while his copy turned. Only the sign of x turns;
/// the size stays the original's. Unity-free, so it is tested without the game.
/// </summary>
internal static class HiddenFacing {
    /// <summary>
    /// The hidden original's local x scale once it faces as its copy: the signs of the two world x scales say the
    /// facing (a turned parent flips the local sign against the world's). A flat scale is left as it is.
    /// </summary>
    public static float TurnedX(float copyWorldX, float hiddenWorldX, float hiddenLocalX) =>
        copyWorldX == 0 || hiddenWorldX == 0 || copyWorldX > 0 == hiddenWorldX > 0 || !CopiesFacing()
            ? hiddenLocalX
            : -hiddenLocalX;

    /// <summary>The switch: skipped in a twin, the hidden original keeps its own facing.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CopiesFacing() => true;
}
