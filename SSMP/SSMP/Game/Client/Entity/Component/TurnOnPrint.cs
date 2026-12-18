using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>(coop, 0.7 hits) Print only, NOTES 2040: one line each time an SSMP path turns a copy's object or
/// collider on in this game, with the object's path and the frame (blade_size: the copy's Blades on 0.2 s before
/// their replay).</summary>
internal static class TurnOnPrint {
    public static void Line(string path, GameObject gameObject) => Print("on", path, gameObject);

    /// <summary>(coop, 0.7 hits) Print only, NOTES 2056: the same line for a switch-off (blast_skip: the children
    /// snapshot's off against the skip).</summary>
    public static void Off(string path, GameObject gameObject) => Print("off", path, gameObject);

    private static void Print(string how, string path, GameObject gameObject) {
        var name = gameObject.name;
        for (var t = gameObject.transform.parent; t != null; t = t.parent) name = t.name + "/" + name;
        Logger.Info($"(print) turned {how} by {path}: {name}, frame {Time.frameCount}");
    }
}
