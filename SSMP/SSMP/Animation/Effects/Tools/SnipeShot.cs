using System;
using System.Collections.Generic;
using SSMP.Internals;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.1) The Weaver Silkshot's shot. It fires nothing that flies: the hero's own SnipeShot Impact is set where the
/// shot meets a wall or ends, and its Trail, a line back to the hero, is what hurts. Sent as it fires, with the impact's
/// place and facing and the line's length; the other games show a copy of that object on that player, which hurts
/// nothing (RemoteToolCopy).
/// </summary>
internal class SnipeShot : BaseAttackTool {
    /// <summary>The state of the hero's tool FSM that fires it, the impact set and the line sized.</summary>
    public const string State = "WebShot W Fire";

    private const string ImpactPath = "Tool Effects/WebShot Effects/SnipeShot Impact";
    private const string TrailName = "SnipeShot Trail";

    /// <summary>The effect info's length: the pouch, then five floats.</summary>
    private const int Length = 1 + 5 * 4;

    /// <summary>Each player's copy, shown again on each shot (it hides itself: DeactivateAfterDelay).</summary>
    private static readonly Dictionary<GameObject, GameObject> Copies = new();

    /// <summary>The effect info of the shot this game's hero just fired, or null if her impact isn't there.</summary>
    public static byte[]? Info() {
        var hero = HeroController.instance.transform;
        var impact = hero.Find(ImpactPath);
        var trail = impact ? impact.Find(TrailName) : null;
        if (!trail) return null;

        var place = impact!.position - hero.position;
        float[] values = [place.x, place.y, place.z, Mathf.Sign(impact.lossyScale.x), trail!.localScale.x];
        var info = new byte[Length];
        info[0] = (byte) (HasPoison() ? 1 : 0);
        for (var i = 0; i < values.Length; i++) BitConverter.GetBytes(values[i]).CopyTo(info, 1 + 4 * i);
        return info;
    }

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() => [];

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (effectInfo is not { Length: Length } || !HeroController.instance) return;
        var original = HeroController.instance.transform.Find(ImpactPath);
        if (!original) return;

        if (!Copies.TryGetValue(playerObject, out var copy) || !copy) {
            copy = Object.Instantiate(RemoteToolCopy.PrefabFor(original.gameObject), playerObject.transform);
            Copies[playerObject] = copy;
        }

        float Value(int i) => BitConverter.ToSingle(effectInfo, 1 + 4 * i);
        copy.SetActive(false);
        copy.transform.position = playerObject.transform.position + new Vector3(Value(0), Value(1), Value(2));
        var scale = copy.transform.localScale;
        scale.x = Mathf.Abs(scale.x) * Value(3) * Mathf.Sign(playerObject.transform.lossyScale.x);
        copy.transform.localScale = scale;
        if (copy.transform.Find(TrailName) is { } trail) {
            var length = trail.localScale;
            length.x = Value(4);
            trail.localScale = length;
        }

        RemoteToolCopy.WithPouch(EffectIsPoisoned(effectInfo), () => copy.SetActive(true));
    }
}
