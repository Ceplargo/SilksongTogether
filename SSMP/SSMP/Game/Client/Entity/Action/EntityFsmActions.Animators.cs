using System.Collections;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;

// ReSharper disable UnusedMember.Local

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.3) Two actions SSMP never sent: what the Blue Whale's water burst and Lost Lace's Silk play
/// (CopyLooks.PlaysAnimator), and the explosions along her body as she charges in her second phase (PlayParticleEmitterBool:
/// no other FSM has it), whose particles make rock_roller_trail_explode, so the friend mostly heard and saw none (NOTES 3741).
/// </summary>
internal static partial class EntityFsmActions {
    #region AnimatorPlay

    /// <summary>Builds network data from the FSM action: the state's name, which may be a variable of the FSM's.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimatorPlay action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null || !CopyLooks.PlaysAnimator(target.name)) return false;
        data.Packet.Write(action.stateName.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action: played now, or each frame until the scene host's FSM leaves the state,
    /// as the action's everyFrame does (her intro holds the burst at its first frame so).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimatorPlay action) {
        if (data == null) return; // a start-up state's: none of her start-up plays it
        var state = data.Packet.ReadString();
        Play();
        if (!action.everyFrame) return;

        new ActionInState {
            Fsm = action.Fsm, StateName = action.State.Name, Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Hold())
        }.Register();
        return;

        IEnumerator Hold() {
            while (true) {
                yield return null;
                if (action.Fsm.GameObject == null) yield break;
                Play();
            }
        }

        void Play() {
            var animator = GetAnimator(action.Fsm, action.gameObject);
            if (animator == null || !animator.isActiveAndEnabled) return; // as the game: one switched off plays nothing
            animator.Play(state, action.layer.IsNone ? -1 : action.layer.Value,
                action.normalizedTime.IsNone ? float.NegativeInfinity : action.normalizedTime.Value);
        }
    }

    #endregion

    #region PlayParticleEmitterBool

    /// <summary>Builds network data from the FSM action: sent only where the scene host's game played it.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterBool action) =>
        action.CheckBool.Value;

    /// <summary>Applies network data to the FSM action, as the game plays it.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterBool action) {
        if (data == null) return;
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null || !target.TryGetComponent<ParticleSystem>(out var particles)) return;
        if (action.emit.Value > 0) {
            particles.Emit(action.emit.Value);
            return;
        }

        if (action.resetIfPlaying && particles.isPlaying) particles.Stop();
        particles.Play();
    }

    #endregion
}
