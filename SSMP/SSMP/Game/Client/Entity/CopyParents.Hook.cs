using System;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>(coop, 0.7.3) The hooks on GetParent and GetGrandparent (CopyParents.cs).</summary>
internal static partial class CopyParents {
    private static Hook? _parentHook;
    private static Hook? _grandparentHook;

    /// <summary>Hook both; a hook that fails (a game update renamed it) is logged and both stay as they were.</summary>
    public static void Register() {
        try {
            _parentHook ??= new Hook(typeof(GetParent).GetMethod(nameof(GetParent.OnEnter))!,
                (Action<GetParent> orig, GetParent self) => {
                    orig(self);
                    Give(self, self.gameObject, self.storeResult, 1);
                });
            _grandparentHook ??= new Hook(typeof(GetGrandparent).GetMethod(nameof(GetGrandparent.OnEnter))!,
                (Action<GetGrandparent> orig, GetGrandparent self) => {
                    orig(self);
                    Give(self, self.gameObject, self.storeResult, 2);
                });
        } catch (Exception e) {
            Logger.Error($"Could not hook GetParent, a boss's talk may miss its arena in the other games:\n{e}");
        }
    }

    /// <summary>Take the hooks off.</summary>
    public static void Deregister() {
        _parentHook?.Dispose();
        _grandparentHook?.Dispose();
        _parentHook = _grandparentHook = null;
    }

    private static void Give(FsmStateAction action, FsmOwnerDefault of, FsmGameObject result, int levels) {
        if (result.Value != null || action.Fsm.GetOwnerDefaultTarget(of) is not { } copy || copy == null) return;
        if (Entity.OriginalOf(copy) is not { } original || original == null || !Finds(original.name)) return;
        var above = original.transform.parent;
        if (levels == 2 && above != null) above = above.parent;
        if (above != null) result.Value = above.gameObject;
    }
}
