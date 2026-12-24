using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Fsm;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.1) A shot of a tool the hero's tool FSM fires (a Silkshot's bullet, a rosary of the Rosary Cannon, a
/// Voltvessel): sent as it leaves, with its place, speed, turn and size, and shot again in the other games from the
/// same prefab, where it hurts nothing (RemoteToolCopy).
/// </summary>
internal class ToolShot : BaseAttackTool {
    /// <summary>The effect info's length: the pouch, then eight floats.</summary>
    private const int Length = 1 + 8 * 4;

    /// <summary>The game's name of the tool.</summary>
    public string Tool { get; }

    /// <summary>The state of the hero's tool FSM that fires one shot and keeps it in its "Projectile" variable.</summary>
    public string State { get; }

    public ToolShot(string tool, string state) {
        Tool = tool;
        State = state;
    }

    /// <summary>The effect info of one shot this game's hero just fired.</summary>
    public static byte[] Info(GameObject shot) {
        var hero = HeroController.instance.transform.position;
        var place = shot.transform.position - hero;
        var velocity = shot.TryGetComponent<Rigidbody2D>(out var body) ? body.linearVelocity : Vector2.zero;
        var scale = shot.transform.localScale;
        float[] values = [place.x, place.y, place.z, velocity.x, velocity.y, shot.transform.eulerAngles.z, scale.x, scale.y];

        var info = new byte[Length];
        info[0] = (byte) (HasPoison() ? 1 : 0);
        for (var i = 0; i < values.Length; i++) BitConverter.GetBytes(values[i]).CopyTo(info, 1 + 4 * i);
        return info;
    }

    /// <summary>(coop, 0.7.1) Whether this game sends its hero's shots: shot_tools' twin switches it off.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Sends() => true;

    /// <summary>The prefab the state shoots, read off this game's own hero.</summary>
    private GameObject? Prefab() {
        var state = HeroController.instance ? HeroController.instance.toolsFSM.GetState(State) : null;
        return state?.Actions.Select(a => a switch {
            SpawnObjectFromGlobalPool spawn => spawn.gameObject.Value,
            SpawnProjectileV2 projectile => projectile.Prefab.Value,
            _ => null
        }).FirstOrDefault(p => p);
    }

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() => [];

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (effectInfo is not { Length: Length } || Prefab() is not { } prefab) return;

        float Value(int i) => BitConverter.ToSingle(effectInfo, 1 + 4 * i);
        var place = playerObject.transform.position + new Vector3(Value(0), Value(1), Value(2));
        var shot = RemoteToolCopy.Throw(prefab, place, playerObject, Tool, EffectIsPoisoned(effectInfo));
        shot.transform.rotation = Quaternion.Euler(0, 0, Value(5));
        shot.transform.localScale = new Vector3(Value(6), Value(7), shot.transform.localScale.z);
        if (shot.TryGetComponent<Rigidbody2D>(out var body)) body.linearVelocity = new Vector2(Value(3), Value(4));
    }

    /// <summary>
    /// Sends each shot of this tool that this game's hero fires: an action after the last of the state's own, so the
    /// shot has its speed and place.
    /// </summary>
    public void Hook(PlayMakerFSM toolsFsm, Action<byte[]> send) {
        AfterState(toolsFsm, State, $"SSMP {Tool} shot", fsm =>
            fsm.FsmVariables.FindFsmGameObject("Projectile")?.Value is { } shot && shot ? Info(shot) : null, send);
    }

    /// <summary>The twin's switch (shot_tools+spray): false sends no rosary of the Cannon's turn.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SpraySends() => true;

    /// <summary>The Rosary Cannon's turn: its spray, flung one by one over time, never stored in a variable.</summary>
    public const string SprayState = "Shoot Turn";

    private static readonly AccessTools.FieldRef<FlingObjectsFromGlobalPoolTime, float> FlingTimer =
        AccessTools.FieldRefAccess<FlingObjectsFromGlobalPoolTime, float>("timer");

    private static readonly AccessTools.FieldRef<RigidBody2dActionBase, Rigidbody2D> FlungBody =
        AccessTools.FieldRefAccess<RigidBody2dActionBase, Rigidbody2D>("rb2d");

    /// <summary>
    /// (coop, 0.7.1) Each rosary the Cannon's turn flings is sent as a shot of the Cannon: a hook after its fling
    /// action reads, each frame of that state, whether the fling's timer started again (it flung) and the body it flung.
    /// </summary>
    public static void HookSpray(PlayMakerFSM toolsFsm, Action<byte[]> send) {
        var state = toolsFsm.GetState(SprayState);
        if (state == null) return;
        var at = Array.FindIndex(state.Actions, a => a is FlingObjectsFromGlobalPoolTime);
        if (at < 0) return;
        var fling = (FlingObjectsFromGlobalPoolTime) state.Actions[at];
        var last = -1f; // unknown at the state's start: its body is the last use's until it flings (0.05 s later)
        var name = "SSMP Rosary Cannon spray";
        var hooked = Array.FindIndex(state.Actions, a => a is FsmStateActionInjector injector && injector.Name == name);
        FsmStateActionInjector.InjectUpdate(state, _ => {
            var timer = FlingTimer(fling);
            var flung = last >= 0 && timer < last && FlungBody(fling) is { } body && body;
            last = timer;
            if (flung && Sends() && SpraySends()) send(Info(FlungBody(fling).gameObject));
        }, hooked >= 0 ? hooked : at + 1, name);
        FsmStateActionInjector.Inject(state, _ => last = -1f, 0, "SSMP Rosary Cannon spray start");
    }

    /// <summary>
    /// Runs info after the last of a state's own actions each time it is entered, and sends what it gives, unless this
    /// game sends none (Sends).
    /// </summary>
    public static void AfterState(PlayMakerFSM fsm, string stateName, string name, Func<PlayMakerFSM, byte[]?> info,
        Action<byte[]> send) {
        var state = fsm.GetState(stateName);
        if (state == null) return;
        // hooked before: its own injector is replaced where it stands
        var at = Array.FindIndex(state.Actions, a => a is FsmStateActionInjector injector && injector.Name == name);
        if (at < 0) at = state.Actions.Length;
        FsmStateActionInjector.Inject(state, self => {
            if (Sends() && info(self) is { } bytes) send(bytes);
        }, at, name);
    }
}
