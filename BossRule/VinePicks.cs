using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker.Actions;

namespace BossRule;

/// <summary>(0.7.3) The Blue Whale's vines, the same in every game (VineDraws).</summary>
internal static class VinePicks {
    /// <summary>Harmony postfix on GetRandomChild.OnEnter, which many FSMs run: the state's name is compared first.</summary>
    public static void Postfix(GetRandomChild __instance) {
        if (__instance.State?.Name is not ("Grow Regular" or "Grow Alt") || !Alike()) return;
        var parent = __instance.Fsm.GetOwnerDefaultTarget(__instance.gameObject);
        if (parent == null || VineDraws.Pick(__instance.Owner.name, __instance.Owner.transform.position.x,
                parent.transform.childCount) is not { } pick) return;
        __instance.storeResult.Value = parent.transform.GetChild(pick).gameObject;
    }

    /// <summary>Harmony postfix on SelectRandomString.OnEnter: the clip of the tendril her Bit Animator is at.</summary>
    public static void TendrilPostfix(SelectRandomString __instance) {
        if (__instance.Fsm?.Name != "Bit Animator" || !TendrilsAlike()) return;
        if (__instance.Fsm.Variables.FindFsmGameObject("Object Crt")?.Value is not { } tendril ||
            VineDraws.Clip(tendril.name, __instance.State.Name, __instance.strings.Length) is not { } clip) return;
        __instance.storeString.Value = __instance.strings[clip].Value;
        // her mouth idles or roars before each attack: a copy's Control has the name ready by then
        var control = __instance.Fsm.GameObject.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control");
        if (control?.FsmVariables.FindFsmString("Anim") is { } cast)
            cast.Value = VineDraws.CastEvent(__instance.State.Name, cast.Value ?? "");
    }

    /// <summary>Not inlined: a check's twin switches it off (each game's own clips).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TendrilsAlike() => true;

    /// <summary>Not inlined: a check's twin switches it off (each game's own draw).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Alike() => true;
}
