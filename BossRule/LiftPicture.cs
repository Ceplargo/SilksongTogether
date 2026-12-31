using System;
using System.Collections.Generic;
using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7.1 looks, S44; known differences, 2026-12-12) Each game's lift answers its own hero, so a riding player rose or
/// fell on nothing on the other screens: what the rider's game tells the room of its lift, and which lift a game draws,
/// for LiftPictures. The ride itself is never shared: it carried the rider back down (NOTES 519). Unity-free, so
/// BossRule.Tests compiles it.
/// </summary>
internal static class LiftPicture {
    /// <summary>Every lift that answers a hero's place (the room dumps: the five with a Lift Control or LiftControl).</summary>
    public static readonly Dictionary<string, string[]> Lifts = new() {
        ["Dock_01"] = ["Mines Lift", "Mines Lift (1)"],
        ["Room_Forge"] = ["Mines Lift"],
        ["Belltown_06"] = ["Lift Control/Mines Lift"],
        ["Bonetown"] = ["Black Thread States/Normal World/Bonetown Lift Sequence/Bonetown Lift"],
        ["Organ_01"] = ["Lift Group/Hornet_cage_rect_lift_organ (1)"]
    };

    /// <summary>A ride not told of for this long is over: its player is off the lift, out of the room or gone.</summary>
    public const float GoneS = 1.2f;
    private const float MovingEveryS = 0.2f, RestingEveryS = 0.5f, GoesOnS = 0.4f;
    private const float SameU = 0.3f, JumpU = 0.5f, LongFrameS = 0.05f;

    /// <summary>The room word: the lift, its height and speed, and its rider (last: a username may hold "|").</summary>
    public static string Word(string path, float y, float speed, string player) =>
        string.Format(CultureInfo.InvariantCulture, "{0}|{1:0.###}|{2:0.###}|{3}", path, y, speed, player);

    public static (string Path, float Y, float Speed, string Player)? Parse(string word) =>
        word.Split(['|'], 4) is [var path, var at, var by, var player]
        && float.TryParse(at, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
        && float.TryParse(by, NumberStyles.Float, CultureInfo.InvariantCulture, out var speed)
            ? (path, y, speed, player) : null;

    /// <summary>Whether a hero that far from the lift's place is on it, a jump on it included.</summary>
    public static bool On(float dx, float dy) => InShaft(dx) && dy is > -1.5f and < 6.5f;

    /// <summary>Whether this game's own lift, so far from its hero, stays drawn: they are on it, or in its way.</summary>
    public static bool InUse(float dx, float dy, bool moves) => On(dx, dy) || moves && InShaft(dx);

    private static bool InShaft(float dx) => Math.Abs(dx) < 2.4f;

    /// <summary>The lift's speed by its step this frame, eased; a long frame's step can come on the frame after it, so
    /// neither tells anything.</summary>
    public static float Speed(float was, float step, float dt, float dtBefore) {
        if (step == 0f) return 0f;
        var now = step / Math.Max(dt, 0.001f);
        if (was * step <= 0f) return now;
        return Math.Max(dt, dtBefore) > LongFrameS ? was : was + (now - was) * 0.3f;
    }

    /// <summary>Whether to tell of a lift with this game's hero on it now: as it starts, stops or jumps, and every while.</summary>
    public static bool Tells(bool moves, bool was, float since, float off) =>
        moves != was || Math.Abs(off) > JumpU || since > (moves ? MovingEveryS : RestingEveryS);

    /// <summary>Where a lift told of age s ago is now.</summary>
    public static float At(float y, float speed, float age) => y + speed * Math.Min(age, GoesOnS);

    /// <summary>Whether the other player's lift is drawn: wherever this game's own is not. (0.7.4) Also while this player
    /// rides their own or it is on its way (both): two lifts are in use then, and each player is seen on theirs.</summary>
    public static bool Shows(bool ownInUse, float apart, bool both) => (both || !ownInUse) && apart > SameU;

    /// <summary>Whether this game's own lift is not drawn beside the other player's: only one nobody uses.</summary>
    public static bool HidesOwn(bool ownInUse, bool shows) => shows && !ownInUse;
}
