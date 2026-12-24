using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using HutongGames.PlayMaker.Actions;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.1) Hornet's pose while she uses a tool of the hero's tool FSM (Delver's Drill, the Needle Phial, the Plasmium
/// Phial, Flintslate, the Silkshots, the Rosary Cannon, the Voltvessels, the Snare Setter): the game hides her own sprite
/// and plays the pose on a sprite of its own, Tool Hornet, with the Silkshots' gun on another. At the end of each state
/// of that FSM this game sends the two clips when they changed, or when the state played one again; the other games
/// play them on copies of the two sprites on that player (BossRule's HeroHides already hides its own sprite there).
/// </summary>
internal class ToolPose : BaseAttackTool {
    private const string ToolPath = "Tool Effects/Tool Hornet";
    private const string GunPath = "Tool Effects/WebShot Effects/Gun Sprite";
    private const string Ended = "|";

    /// <summary>What this game last sent.</summary>
    private static string _sent = Ended;

    /// <summary>Each player's copies of the two sprites.</summary>
    private static readonly Dictionary<GameObject, (GameObject Tool, GameObject Gun)> Copies = new();

    /// <summary>The twin's switch (pose_tools): false sends no pose.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Sends() => true;

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() => [];

    /// <summary>Sends this game's pose at the end of each state of its tool FSM (ToolShot.AfterState).</summary>
    public static void Hook(PlayMakerFSM toolsFsm, Action<byte[]> send) {
        foreach (var state in toolsFsm.FsmStates) {
            var plays = state.Actions.Any(a => a is Tk2dPlayAnimation or Tk2dPlayAnimationWithEvents);
            ToolShot.AfterState(toolsFsm, state.Name, "SSMP tool pose", _ => Changed(plays), info => {
                send(info);
                if (_sent == Ended) MonoBehaviourUtil.Instance.StartCoroutine(EndAgain(send));
            });
        }
    }

    /// <summary>This game's pose if it changed since the last sent, or played again; else null.</summary>
    private static byte[]? Changed(bool plays) {
        if (!Sends()) return null;
        var now = Now();
        if (now == _sent && !(plays && now != Ended)) return null;
        _sent = now;
        return Encoding.UTF8.GetBytes(now);
    }

    /// <summary>"pose clip|gun clip" while the hero's own sprite is hidden for a tool, else "|".</summary>
    private static string Now() {
        var hero = HeroController.instance;
        if (!hero || !hero.TryGetComponent<MeshRenderer>(out var mesh) || mesh.enabled) return Ended;
        var tool = Clip(hero.transform.Find(ToolPath));
        return tool == null ? Ended : $"{tool}|{Clip(hero.transform.Find(GunPath))}";
    }

    private static string? Clip(Transform? sprite) =>
        sprite && sprite!.gameObject.activeInHierarchy && sprite.TryGetComponent<tk2dSpriteAnimator>(out var animator)
            ? animator.CurrentClip?.name : null;

    /// <summary>Sends the end of a pose again a little later while it still has none: SSMP never resends a player's
    /// actions, and a lost end would leave the player hidden in the other games.</summary>
    private static IEnumerator EndAgain(Action<byte[]> send) {
        foreach (var wait in new[] { 0.1f, 0.5f, 1.4f }) {
            yield return new WaitForSecondsRealtime(wait);
            if (_sent != Ended) yield break;
            send(Encoding.UTF8.GetBytes(Ended));
        }
    }

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (effectInfo == null || !HeroController.instance) return;
        var names = Encoding.UTF8.GetString(effectInfo).Split('|');
        if (names.Length != 2) return;

        var hero = HeroController.instance.transform;
        if (!Copies.TryGetValue(playerObject, out var copies) || !copies.Tool || !copies.Gun) {
            if (copies.Tool) Object.Destroy(copies.Tool);
            if (copies.Gun) Object.Destroy(copies.Gun);
            if (CopyOf(hero.Find(ToolPath), hero, playerObject) is not { } tool ||
                CopyOf(hero.Find(GunPath), hero, playerObject) is not { } gun) return;
            Copies[playerObject] = copies = (tool, gun);
        }

        var shown = names[0].Length > 0;
        if (!shown) {
            ToolSounds.StopLoops(playerObject);
            ToolEffects.StopInState(playerObject);
        }
        Show(copies.Tool, shown ? names[0] : "");
        Show(copies.Gun, shown ? names[1] : "");
    }

    /// <summary>A copy of one of the hero's sprites, on the player at the same place: it hurts nothing (RemoteToolCopy).</summary>
    private static GameObject? CopyOf(Transform? original, Transform hero, GameObject playerObject) {
        if (!original) return null;
        var copy = Object.Instantiate(RemoteToolCopy.PrefabFor(original!.gameObject), playerObject.transform);
        copy.SetActive(false);
        copy.transform.localPosition = hero.InverseTransformPoint(original.position);
        copy.transform.localScale = original.localScale;
        return copy;
    }

    private static void Show(GameObject copy, string clip) {
        if (clip.Length == 0 || !copy.TryGetComponent<tk2dSpriteAnimator>(out var animator) ||
            animator.GetClipByName(clip) is not { } found) {
            copy.SetActive(false);
            return;
        }

        copy.SetActive(true);
        animator.Play(found, 0f, found.fps);
    }
}
