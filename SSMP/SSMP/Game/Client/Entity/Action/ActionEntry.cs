using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.3) Where an action's start is heard. Mono compiles a generic class's method once for all its component
/// types, so a hook on SetBoxColliderConfig's "OnEnter" (GetComponentFsmStateAction's, for box configs) ran for every
/// action of that family, and each then fetched a box config as its component: an Understore Small's StartWalkerV2 and
/// StopWalkerV2 called the walker's code on one, which threw or read other memory (two crashes of the host's game in
/// Under_06 and Under_11), and a talk found no talk part on its character and could leave the player without control after
/// it. Such an action is heard at its own "DoAction". Unity-free, so it is tested without the game.
/// </summary>
internal static class ActionEntry {
    /// <summary>The method to hook for an action's start: one no other component type shares.</summary>
    public static MethodInfo Of(Type type) {
        var enter = type.GetMethod("OnEnter")!;
        return enter.DeclaringType!.IsGenericType && AvoidsShared()
            ? type.GetMethod("DoAction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            : enter;
    }

    /// <summary>Not inlined: walker_actions' twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool AvoidsShared() => true;
}
