using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;

namespace BossRule;

/// <summary>
/// (0.7.1 world; NOTES 3207) What a Breakable's break does beyond the break: BrokenProps leaves such a prop whole for a
/// player who comes in later. One that gives rosaries, shards, silk or an item, so that player can still break it for
/// their own; and one that sets something else off (an event to another object, an object switched on), which the
/// game's "already broken" look would leave out.
/// </summary>
internal static class PropGives {
    private static readonly string[] Drops =
        ["smallGeoDrops", "mediumGeoDrops", "largeGeoDrops", "largeSmoothGeoDrops", "shellShardDrops", "silkDrops"];

    /// <summary>Why a prop stays whole, or null for a plain one.</summary>
    public static string? What(Breakable prop) {
        var t = Traverse.Create(prop);
        if (Drops.Any(f => End(t.Field(f)) > 0)) return "it gives rosaries, shards or silk";
        if (t.Field("silkHits").GetValue<int>() > 0 || t.Field("silkGain").GetValue<int>() > 0) return "it gives silk";
        if (t.Field("itemDropGroups").GetValue() is Array { Length: > 0 }) return "it gives an item";
        if (prop.flingObjectRegister is { Length: > 0 } || prop.containingParticles is { Length: > 0 } ||
            t.Field("flingDrops").GetValue<GameObject[]>() is { Length: > 0 }) return "something comes out of it";
        if (t.Field("hitEventReciever").GetValue<GameObject>() || t.Field("forwardBreakEvent").GetValue<bool>() ||
            Calls(prop.OnBreak) || Calls(prop.OnBroken)) return "its break sets something off";
        if (prop.GetComponent<PlayMakerFSM>()) return "it runs on a script of its own";  // Bonetown's globe
        return null;
    }

    private static int End(Traverse range) =>
        range.Field("End").FieldExists() ? range.Field("End").GetValue<int>() : range.Property("End").GetValue<int>();

    private static bool Calls(UnityEvent? e) =>
        e != null && Enumerable.Range(0, e.GetPersistentEventCount()).Any(i => e.GetPersistentTarget(i) is { } on && on && on is not NoiseMaker);  // a noise is for enemies near the break
}
