using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace BossRule;

/// <summary>
/// (0.7.1 hits) DeadLoads on the game's own list: before a room load goes through it, and after any scene loaded, so a
/// boss scene that comes in after its loader is gone is unloaded, not left behind the menu or beside the one the next
/// entry loads.
/// </summary>
internal static class SceneLoaders {
    private static readonly AccessTools.FieldRef<SceneAdditiveLoadConditional, AsyncOperationHandle<SceneInstance>?> LoadOp =
        AccessTools.FieldRefAccess<SceneAdditiveLoadConditional, AsyncOperationHandle<SceneInstance>?>("loadOp");

    private static readonly List<SceneAdditiveLoadConditional> Listed = (List<SceneAdditiveLoadConditional>) AccessTools
        .Field(typeof(SceneAdditiveLoadConditional), "_additiveSceneLoads").GetValue(null);

    /// <summary>SceneAdditiveLoadConditional.Unload(Scene, List)'s prefix, and SceneManager.sceneLoaded's.</summary>
    public static void DropDestroyed() => DeadLoads.Drop(Listed, loader => loader == null, loader => {
        Debug.Log("[BossRule] A boss scene's loader was gone before its scene loaded: taken off the game's list");
        if (LoadOp(loader) is not { } load || !load.IsValid()) return; // never began, or went with its room
        if (load.IsDone) Unload(load);
        else load.Completed += Unload;
    });

    private static void Unload(AsyncOperationHandle<SceneInstance> load) {
        if (!load.IsValid() || load.Status != AsyncOperationStatus.Succeeded || !load.Result.Scene.isLoaded) return;
        Debug.Log($"[BossRule] {load.Result.Scene.name} loaded after its loader was gone: unloaded");
        Addressables.UnloadSceneAsync(load);
    }
}
