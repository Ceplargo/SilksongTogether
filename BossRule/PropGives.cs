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
        // (0.7.3) a group under a whole chance never drops: Breakable.Break skips it (87 sacks hold one of 0.001)
        if (t.Field("itemDropGroups").GetValue() is Array groups &&
            groups.Cast<object>().Any(g => Traverse.Create(g).Field("TotalProbability").GetValue<float>() >= 1f)) return "it gives an item";
        var pieces = (prop.flingObjectRegister ?? []).Select(f => f.referenceObject)
            .Concat((prop.containingParticles ?? []).Select(p => p.Prefab)).Concat(t.Field("flingDrops").GetValue<GameObject[]>() ?? []);
        if (pieces.Any(g => g && !BrokenPropsRule.Debris(g.GetComponentsInChildren<MonoBehaviour>(true)
                .Select(c => c ? c.GetType().Name : "a missing script")))) return "something comes out of it";
        if (t.Field("hitEventReciever").GetValue<GameObject>() || t.Field("forwardBreakEvent").GetValue<bool>() ||
            Calls(prop.OnBreak) || Calls(prop.OnBroken)) return "its break sets something off";
        if (prop.GetComponent<PlayMakerFSM>()) return "it runs on a script of its own";  // Bonetown's globe
        return null;
    }

    /// <summary>(0.7.3) Whether its break takes an airship down: every player's, so it breaks in each game.</summary>
    public static bool Crashes(Breakable prop) => Ship(prop.OnBreak) || Ship(prop.OnBroken);

    private static bool Ship(UnityEvent? e) =>
        e != null && Enumerable.Range(0, e.GetPersistentEventCount()).Any(i => e.GetPersistentTarget(i) is AirshipControl);

    private static int End(Traverse range) =>
        range.Field("End").FieldExists() ? range.Field("End").GetValue<int>() : range.Property("End").GetValue<int>();

    private static bool Calls(UnityEvent? e) =>
        e != null && Enumerable.Range(0, e.GetPersistentEventCount()).Any(i => e.GetPersistentTarget(i) is { } on && on && on is not NoiseMaker);  // a noise is for enemies near the break
}
