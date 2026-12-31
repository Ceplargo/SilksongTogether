using System;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>(coop, 0.7.4) The hook on GetChildCount (DeadChildren.cs).</summary>
internal static partial class DeadChildren {
    private static readonly FieldInfo DeathType =
        typeof(EnemyDeathEffects).GetField("deathType", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static Hook? _countHook;

    /// <summary>Hook the count; a hook that fails (a game update renamed it) is logged and the count stays the game's.</summary>
    public static void Register() {
        try {
            _countHook ??= new Hook(typeof(GetChildCount).GetMethod(nameof(GetChildCount.OnEnter))!, Count);
        } catch (Exception e) {
            Logger.Error($"Could not hook GetChildCount, a script may wait for dead enemies:\n{e}");
        }
    }

    /// <summary>Take the hook off.</summary>
    public static void Deregister() {
        _countHook?.Dispose();
        _countHook = null;
    }

    private static void Count(Action<GetChildCount> orig, GetChildCount self) {
        orig(self);
        var holder = self.Fsm.GetOwnerDefaultTarget(self.gameObject);
        if (holder == null || !LeavesOut()) return;
        var gone = holder.transform.Cast<Transform>().Count(child => Gone(child.gameObject));
        if (gone == 0) return;
        var counter = self.Fsm.GameObject;
        var left = Left(self.storeResult.Value, gone, Entity.CopyOf(counter) is not null || Entity.OriginalOf(counter) is not null);
        if (left == self.storeResult.Value) return;
        Logger.Info($"(coop) {counter.name} counts {left} in {holder.name}: {gone} of its {self.storeResult.Value} died");
        self.storeResult.Value = left;
    }

    private static bool Gone(GameObject child) {
        if (child.activeSelf || Entity.CopyOf(child) is not { } copy) return false;
        var health = child.GetComponent<HealthManager>();
        if (health == null) return false;
        var effects = child.GetComponent<EnemyDeathEffects>();
        var destroys = effects != null && Convert.ToInt32(DeathType.GetValue(effects)) == 0; // DeathTypes.Destroy
        return Gone(true, false, copy == null, destroys, health.hasSpecialDeath, health.hp);
    }
}
