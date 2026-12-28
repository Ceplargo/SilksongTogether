using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3647) The Sea of Sorrow's jelly eggs (TouchBreak) are broken in every game or in none. A hero's touch breaks
/// one by a chance of 0.3, rolled in that hero's game alone (another player's copy never touches one), and two games' swings
/// don't always reach the same ones. Now the game in which one breaks tells the others, which break theirs with its sound
/// and puff, and tells it again when a player comes in and asks for the broken props: gone for them, with neither.
/// </summary>
internal static class EggBreaks {
    public const string Prefix = "Egg broke: ", TellPrefix = "Eggs broken: ";

    /// <summary>Sends to the room's other players; whether one is there. Set by the client add-on.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? Company;

    private static readonly AccessTools.FieldRef<TouchBreak, bool> IsBroken = AccessTools.FieldRefAccess<TouchBreak, bool>("isBroken");
    private static readonly Action<TouchBreak> Break = AccessTools.MethodDelegate<Action<TouchBreak>>(AccessTools.Method(typeof(TouchBreak), "Break"));
    private static bool _told;

    /// <summary>The switch broken_props+eggs turns off (a skipped bool method returns false): each game's eggs are its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>Harmony postfix of TouchBreak.Break: one broke here.</summary>
    public static void BreakPostfix(TouchBreak __instance) {
        if (!_told && Shares() && Company?.Invoke() == true && GameManager.SilentInstance?.sceneName is { } room)
            Send?.Invoke(room, Prefix + BrokenPropsRule.Write("room", [PlaceOf(__instance)])[0]);
    }

    /// <summary>Whether this room has any: BrokenProps then asks for them too.</summary>
    public static bool Here() => RoomScan.All<TouchBreak>().Count > 0;

    /// <summary>A player who came into this room asks for what is broken in it (BrokenProps' ask).</summary>
    public static void Asked(string room) {
        if (!Shares() || room != GameManager.SilentInstance?.sceneName) return;
        var broken = RoomScan.All<TouchBreak>().Where(e => IsBroken(e)).Select(PlaceOf).ToList();
        if (broken.Count == 0) return;
        foreach (var text in BrokenPropsRule.Write("room", broken)) Send?.Invoke(room, TellPrefix + text);
    }

    /// <summary>Another player's game names eggs broken there. late: broken before this player came in, so they are just
    /// gone.</summary>
    public static void Heard(string room, string text, bool late) {
        if (!Shares() || room != GameManager.SilentInstance?.sceneName || BrokenPropsRule.Read(text) is not { } told) return;
        var eggs = RoomScan.All<TouchBreak>();
        var places = eggs.Select(PlaceOf).ToList();
        foreach (var sent in told.Broken) {
            var i = BrokenPropsRule.Pick(places, sent);
            if (i < 0 || IsBroken(eggs[i])) continue;
            if (late) {
                IsBroken(eggs[i]) = true;
                eggs[i].OnBreak?.Invoke();  // takes its picture away
                continue;
            }

            _told = true;
            try {
                Break(eggs[i]);
            } finally {
                _told = false;
            }
        }
    }

    private static (string Name, float X, float Y) PlaceOf(TouchBreak egg) => (egg.name, egg.transform.position.x, egg.transform.position.y);
}
