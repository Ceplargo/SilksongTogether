using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.5.1 Enemies B, Task 8) The game side of <see cref="CopyFacings"/>: in a game that is not its room's scene host, as
/// one of those readers' GetScale or SendEventByScale reads the room's own (hidden) object, that object first takes the x
/// facing of SSMP's copy of it (the root object of its name and "(Clone)"), so the read sees the boss as the players do.
/// </summary>
internal static class CopyFacing {
    /// <summary>Whether this game is its room's scene host, and whether it is in a co-op session; set by the client
    /// add-on.</summary>
    public static Func<bool>? SceneHost, Connected;

    private static readonly HashSet<string> Logged = new();

    /// <summary>Harmony prefix on GetScale.OnEnter (the Air Spear).</summary>
    public static void GetScalePrefix(GetScale __instance) => Take(__instance.Fsm, __instance.gameObject);

    /// <summary>Harmony prefix on SendEventByScale.OnEnter (the Uppercut Spear's Dir).</summary>
    public static void SendEventByScalePrefix(SendEventByScale __instance) => Take(__instance.Fsm, __instance.gameObject);

    private static void Take(Fsm? fsm, FsmOwnerDefault target) {
        if (Connected?.Invoke() != true || SceneHost?.Invoke() == true) return;
        if (fsm?.Owner is not PlayMakerFSM owner) return;
        var read = fsm.GetOwnerDefaultTarget(target);
        if (read == null || !CopyFacings.Takes(owner.gameObject.name, owner.FsmName, read.name) || !TakesCopyFacing()) return;
        var copy = GameObject.Find(read.name + "(Clone)");
        if (copy == null) return;
        var t = read.transform;
        var x = CopyFacings.LocalX(t.localScale.x, t.lossyScale.x, copy.transform.lossyScale.x);
        if (x == t.localScale.x) return;
        t.localScale = new Vector3(x, t.localScale.y, t.localScale.z);
        if (Logged.Add(owner.gameObject.name + read.name)) {
            Debug.Log($"[BossRule] Copy facing: {owner.gameObject.name}'s read of {read.name} takes its copy's facing ({x})");
        }
    }

    /// <summary>Not inlined: the air spear's twin skips it (CoopQA skip; the method returns false), so the hidden boss
    /// keeps its own facing again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesCopyFacing() => true;
}
