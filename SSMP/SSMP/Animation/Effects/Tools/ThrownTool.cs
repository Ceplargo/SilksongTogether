using System.Collections.Generic;
using System.Linq;
using SSMP.Internals;
using UnityEngine;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.1) A tool the game throws by its shared path (HeroController.ThrowTool: a prefab, a place and a speed),
/// shown in the other games from the same place and in the same direction. It hurts nothing there (RemoteToolCopy).
/// </summary>
internal class ThrownTool : BaseAttackTool {
    private static readonly HashSet<string> Names = [];

    private readonly string _toolName;

    public ThrownTool(string toolName) {
        _toolName = toolName;
        Names.Add(toolName);
    }

    /// <summary>Whether this game's current throw is the Quick Sling's second one, which some tools throw otherwise.</summary>
    public static bool AutoThrow { get; set; }

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() {
        var state = HeroController.instance.cState;
        return [
            (byte) (HasPoison() ? 1 : 0),
            (byte) (state.wallSliding ? 1 : 0),
            (byte) (state.facingRight ? 1 : 0),
            (byte) (AutoThrow ? 1 : 0)
        ];
    }

    /// <summary>
    /// The effect info that tells the other games how many of a tool this player has left out and how many of those are
    /// Cogflies that smoke, or null for a tool that isn't followed so. A Cogfly with no health left is as good as gone:
    /// its burst takes over a second.
    /// </summary>
    public static byte[]? LeftInfo(ToolItem? tool) {
        if (!tool || !Names.Contains(tool!.name)) return null;

        int left = 0, smoking = 0;
        if (ToolItemLimiter._lookup.TryGetValue(tool, out var tracker)) {
            foreach (var limiter in tracker.ActiveLimiters) {
                var isFly = limiter.TryGetComponent<ClockworkHatchling>(out var fly);
                if (isFly && Broken(fly)) continue;
                left++;
                if (isFly && Smoking(fly)) smoking++;
            }
        }

        return [0, 0, 0, 0, (byte) Mathf.Min(left, 255), (byte) Mathf.Min(smoking, 255)];
    }

    /// <summary>Whether a Cogfly's hits have used up its health.</summary>
    public static bool Broken(ClockworkHatchling fly) => fly.hpCurrent - fly.hitCount <= 0;

    /// <summary>Whether a Cogfly's hits have worn it down to its smoke (ClockworkHatchling.LowHealthCheck).</summary>
    public static bool Smoking(ClockworkHatchling fly) => (fly.hpCurrent - fly.hitCount) * 3 < fly.hp;

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (effectInfo is not { Length: >= 4 }) return;
        if (effectInfo.Length > 5) {
            RemoteToolCopy.KeepNewest(playerObject, _toolName, effectInfo[4], effectInfo[5]);
            return;
        }

        var tool = ToolItemManager.GetToolByName(_toolName);
        if (!tool || !tool.Usage.ThrowPrefab) return;

        // As HeroController.ThrowTool, with the thrower's side and facing
        var usage = tool.Usage;
        var hero = HeroController.instance;
        var onWall = EffectIsOnWall(effectInfo);
        var right = effectInfo[2] == 1;
        var alt = effectInfo[3] == 1 && usage.UseAltForQuickSling;
        var side = onWall ? -1f : 1f;

        var offset = alt ? usage.ThrowOffsetAlt : usage.ThrowOffset;
        offset.x *= side;
        var point = onWall ? hero.toolThrowWallPoint : hero.toolThrowPoint;
        if (hero.toolThrowClosePoint) {
            var close = At(hero.toolThrowClosePoint, Vector2.zero);
            var reach = At(point, Vector2.zero).x - close.x;
            if (Helper.IsRayHittingNoTriggers(close, new Vector2(Mathf.Sign(reach), 0), Mathf.Abs(reach), 8448)) {
                point = hero.toolThrowClosePoint;
            }
        }

        // The Throwing Ring uses up its thrower's taunt as it wakes: this player's own is kept
        var taunt = hero.ringTauntEffectTimeLeft;
        var thrown = RemoteToolCopy.Throw(
            usage.ThrowPrefab, At(point, offset), playerObject, _toolName, EffectIsPoisoned(effectInfo)
        );
        hero.ringTauntEffectTimeLeft = taunt;

        if (usage.ScaleToHero) {
            var scale = thrown.transform.localScale;
            scale.x = (right ? -side : side) * usage.ThrowPrefab.transform.localScale.x * (usage.FlipScale ? -1 : 1);
            thrown.transform.localScale = scale;
            if (usage.SetDamageDirection && thrown.TryGetComponent<DamageEnemies>(out var damager)) {
                damager.SetDirection(right != onWall ? 0 : 180);
            }
        }

        var velocity = alt ? usage.ThrowVelocityAlt : usage.ThrowVelocity;
        velocity.x *= right ? side : -side;
        if (velocity != Vector2.zero && thrown.TryGetComponent<Rigidbody2D>(out var body)) {
            body.linearVelocity = velocity;
        }

        if (thrown.TryGetComponent<ClockworkHatchling>(out var fly)) {
            fly.hpCurrent = 1000; // its thrower's game says when it smokes and when it breaks (LeftInfo), not its own hits
            fly.hasToolSource = false; // this player's change of tools doesn't clear it
        }

        return;

        // A place on this game's hero, on the thrower facing his way
        Vector3 At(Transform place, Vector2 from) {
            var local = hero.transform.InverseTransformPoint(place.TransformPoint(from));
            return playerObject.transform.position + new Vector3(right ? -local.x : local.x, local.y, local.z);
        }
    }
}
