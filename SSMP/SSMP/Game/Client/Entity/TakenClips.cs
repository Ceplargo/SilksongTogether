using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7 sounds A, NOTES 2146) The clip a takeover started on an original whose state does not wait on it, until
/// the original's next Tk2dPlayAnimationWithEvents: that one replays it from frame 0 if it asks for that clip while it
/// still plays (<see cref="TakeoverStates.ReplaysTakenClip"/>); any other clears the mark.
/// </summary>
internal static class TakenClips {
    private static readonly ConditionalWeakTable<tk2dSpriteAnimator, string> Marks = new();

    private static readonly AccessTools.FieldRef<Tk2dPlayAnimationWithEvents, tk2dSpriteAnimator> Sprite =
        AccessTools.FieldRefAccess<Tk2dPlayAnimationWithEvents, tk2dSpriteAnimator>("_sprite");

    public static void Mark(tk2dSpriteAnimator animator, string clip) {
        Marks.Remove(animator);
        Marks.Add(animator, clip);
    }

    /// <summary>Called before the action's own play (GamePatcher), with its sprite already found by OnEnter.</summary>
    public static void BeforePlay(Tk2dPlayAnimationWithEvents action) {
        var animator = Sprite(action);
        if (animator == null || !Marks.TryGetValue(animator, out var marked)) return;
        Marks.Remove(animator);
        var asked = action.clipName?.Value;
        if (!TakeoverStates.ReplaysTakenClip(marked, animator.CurrentClip?.name, animator.Playing, asked)) return;
        // stopped, tk2d's Play starts it from frame 0
        animator.Stop();
        Logger.Info($"(coop) takeover replay {animator.name}: {asked}, started by the takeover and still playing, plays " +
                    $"again from frame 0 in {action.State?.Name}");
    }
}
