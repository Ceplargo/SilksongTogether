using System;
using System.Collections;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Animation.Effects.Tools;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game.Client;

/// <summary>(coop, 0.7.1) The hooks that keep another player's thrown tool its thrower's in this game (RemoteToolCopy).</summary>
internal partial class GamePatcher {
    private void RegisterThrownToolHooks() {
        ThrownTool.CameTogether = () => {
            Entity.Component.ThrownComponent.CameIn();
            if (ToolsOut.Tells()) MonoBehaviourUtil.Instance.StartCoroutine(SendToolsOut());
        };
        AddHook(typeof(HeroController), "ThrowTool", (Action<HeroController, bool> orig, HeroController self, bool auto) => {
            ThrownTool.AutoThrow = auto;
            orig(self, auto);
        });

        // This player's count of a tool holds no other player's, and the other games hear when one of his is gone
        AddHook(typeof(ToolItemLimiter), "OnEnable", (Action<ToolItemLimiter> orig, ToolItemLimiter self) => {
            if (!self.GetComponent<RemoteToolCopy>()) orig(self);
        });
        AddHook(typeof(ToolItemLimiter), "OnDisable", (Action<ToolItemLimiter> orig, ToolItemLimiter self) => {
            orig(self);
            SendToolsLeft(self);
        });
        AddHook(typeof(ClockworkHatchling), "StartHitLanded", (Action<ClockworkHatchling> orig, ClockworkHatchling self) => {
            orig(self);
            if (ThrownTool.Smoking(self) && self.TryGetComponent<ToolItemLimiter>(out var limiter)) SendToolsLeft(limiter);
        });

        // A copied Cogfly keeps to its thrower, not to this game's hero
        AddHook(typeof(ClockworkHatchling), "GetHeroDistance", (Func<ClockworkHatchling, float> orig, ClockworkHatchling self) =>
            RemoteToolCopy.Of(self)?.Thrower is { } thrower && thrower
                ? Vector2.Distance(self.transform.position, thrower.transform.position)
                : orig(self));
        AddHook(typeof(ClockworkHatchling), "DoChase", (
            Action<ClockworkHatchling, Transform, float, float, float, float, float, Vector2> orig, ClockworkHatchling self,
            Transform target, float distance, float speedMax, float force, float radius, float deceleration, Vector2 offset
        ) => {
            if (target == HeroController.instance.transform && RemoteToolCopy.Of(self)?.Thrower is { } thrower && thrower) {
                target = thrower.transform;
            }

            orig(self, target, distance, speedMax, force, radius, deceleration, offset);
        });

        // (0.7.1 World) The Snare Setter's trap: another player's copy snaps and goes as its game's trap did
        // (ToolEffects.SnareEvent), never on this game's own enemies
        AddHook(typeof(SilkSnare), "OnGroundTriggerEntered",
            (Action<SilkSnare, Collider2D, GameObject> orig, SilkSnare self, Collider2D col, GameObject sender) => {
                if (!RemoteToolCopy.Of(self)) orig(self, col, sender);
            });
        AddHook(typeof(SilkSnare), "Blast", (Func<SilkSnare, IEnumerator> orig, SilkSnare self) => {
            if (!RemoteToolCopy.Of(self)) ToolEffects.SnareEvent(self, ToolEffects.SnareBlast);
            return orig(self);
        });
        AddHook(typeof(SilkSnare), nameof(SilkSnare.End), (Action<SilkSnare> orig, SilkSnare self) => {
            if (!RemoteToolCopy.Of(self) && self.gameObject.activeInHierarchy) ToolEffects.SnareEvent(self, ToolEffects.SnareEnd);
            orig(self);
        });

        // (0.7.1 World) The needle's coating (Flintslate's fire, the pouch's poison): sent as it changes
        AddHook(typeof(HeroNailImbuement), nameof(HeroNailImbuement.SetElement),
            (Action<HeroNailImbuement, NailElements, bool> orig, HeroNailImbuement self, NailElements element, bool primary) => {
                orig(self, element, primary);
                ToolEffects.ImbuementSet(self);
            });

        // What a copy spawns is a copy too
        AddHook(typeof(SpawnObjectFromGlobalPool), nameof(FsmStateAction.OnEnter),
            (Action<SpawnObjectFromGlobalPool> orig, SpawnObjectFromGlobalPool self) => {
                if (RemoteToolCopy.Of(self.Owner) is { } copy) SpawnByCopy(copy, self.gameObject, () => orig(self));
                else orig(self);
            });
        AddHook(typeof(SpawnRandomObjectsRadial), nameof(FsmStateAction.OnEnter),
            (Action<SpawnRandomObjectsRadial> orig, SpawnRandomObjectsRadial self) => {
                if (RemoteToolCopy.Of(self.Owner) is { } copy) SpawnByCopy(copy, self.Prefab, () => orig(self));
                else orig(self);
            });

        // It stops this game's time for nobody (its camera shakes: CameraShakeManagerOnDoShake)
        AddHook(typeof(FreezeMoment), nameof(FsmStateAction.OnEnter), (Action<FreezeMoment> orig, FreezeMoment self) => {
            if (RemoteToolCopy.Of(self.Owner)) self.Finish();
            else orig(self);
        });

        // Its poison tint goes by its thrower's pouch
        AddHook(typeof(ToolItem), "get_IsEquipped", (Func<ToolItem, bool> orig, ToolItem self) =>
            RemoteToolCopy.PouchAs is { } pouch && self == GlobalSettings.Gameplay.PoisonPouchTool ? pouch : orig(self));
        AddHook(typeof(CheckIfToolEquipped), "get_IsTrue", (Func<CheckIfToolEquipped, bool> orig, CheckIfToolEquipped self) => {
            if (RemoteToolCopy.Of(self.Owner) is not { } copy) return orig(self);
            var isTrue = false;
            copy.AsThrower(() => isTrue = orig(self));
            return isTrue;
        });
        AddHook(typeof(ToolBoomerang), "CheckPoison", AsThrower<ToolBoomerang>);
        AddHook(typeof(ToolRing), "CheckPoison", AsThrower<ToolRing>);
        AddHook(typeof(ClockworkHatchling), "CheckPoison", AsThrower<ClockworkHatchling>);
    }

    private static void AsThrower<T>(Action<T> orig, T self) where T : Component {
        if (RemoteToolCopy.Of(self) is not { } copy) {
            orig(self);
            return;
        }

        copy.AsThrower(() => orig(self));
        BaseAttackTool.FixRemoteTool(copy.gameObject); // the Cogfly's check gives its damager poison again
    }

    private static void SpawnByCopy(RemoteToolCopy copy, FsmGameObject prefab, Action spawn) {
        if (prefab.Value && prefab.Value.GetComponentInChildren<DamageEnemies>(true)) {
            prefab.Value = RemoteToolCopy.PrefabFor(prefab.Value);
        }

        copy.AsThrower(spawn);
    }

    /// <summary>
    /// Tells the other games how many of a tool this player still has out (ThrownTool.LeftInfo), and again a little later:
    /// SSMP never resends a player's actions, and a copy whose end was lost would stay out for good.
    /// </summary>
    private void SendToolsLeft(ToolItemLimiter limiter) {
        if (ObjectPool.IsCreatingPool || limiter.GetComponent<RemoteToolCopy>()) return;
        if (SendToolsLeft(limiter.representingTool)) {
            MonoBehaviourUtil.Instance.StartCoroutine(SendToolsLeftAgain(limiter.representingTool));
        }
    }

    private IEnumerator SendToolsLeftAgain(ToolItem tool) {
        foreach (var wait in new[] { 0.1f, 0.5f, 1.4f }) {
            yield return new WaitForSecondsRealtime(wait);
            SendToolsLeft(tool);
        }
    }

    /// <summary>(0.7.2) Tells a player who came in of the tools already out: a few times, as a player's actions are never
    /// sent again and the other game may still be loading the room (ToolsOut.Missing makes each only once).</summary>
    private IEnumerator SendToolsOut() {
        foreach (var wait in new[] { 0.1f, 0.5f, 1.4f }) {
            yield return new WaitForSecondsRealtime(wait);
            if (!_netClient.IsConnected) yield break;
            foreach (var (tool, info) in ThrownTool.Out()) {
                _netClient.UpdateManager.UpdatePlayerAnimation(BaseAttackTool.ToolNameMap[tool], 0, info);
            }
        }
    }

    private bool SendToolsLeft(ToolItem tool) {
        if (!_netClient.IsConnected || ThrownTool.LeftInfo(tool) is not { } info) return false;
        _netClient.UpdateManager.UpdatePlayerAnimation(BaseAttackTool.ToolNameMap[tool.name], 0, info);
        return true;
    }
}
