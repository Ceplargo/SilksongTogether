using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4) The game side of <see cref="VinePods"/>: in the Blue Whale's room the scene host's game tells the room each pod
/// that starts to sizzle, and every other game's same pod sizzles from then on.
/// </summary>
internal static class PodFollow {
    private const float LookEvery = 1f;

    /// <summary>Sends a room word to the room's other players, unlogged; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game is its room's scene host; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private static readonly Dictionary<string, PlayMakerFSM> Pods = new();
    private static readonly HashSet<string> Sizzling = new();
    private static string? _scene;
    private static float _nextLook;

    /// <summary>This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    /// <summary>Every frame in a session.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            Pods.Clear();
            Sizzling.Clear();
            _nextLook = 0f;
            return;
        }

        if (scene != VinePods.Room) return;
        if (Pods.Count == 0 && Time.unscaledTime >= _nextLook) {  // her boss scene loads after the room
            _nextLook = Time.unscaledTime + LookEvery;
            foreach (var pod in RoomScan.All<LifebloodVinePustule>(inactive: true)) {
                if (VinePods.Name(PathOf(pod.transform)) is { } name &&
                    pod.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == VinePods.Script) is { } fsm) Pods[name] = fsm;
            }
        }

        foreach (var (name, fsm) in Pods) {
            if (fsm == null || fsm.ActiveStateName != VinePods.Sizzle) Sizzling.Remove(name);
            else if (Sizzling.Add(name) && VinePods.Together() && SceneHost?.Invoke() == true) Send?.Invoke(scene, VinePods.Prefix + name);
        }
    }

    /// <summary>The scene host's pod starts to sizzle.</summary>
    public static void Echo(string name) {
        if (!VinePods.Together() || SceneHost?.Invoke() == true || !Pods.TryGetValue(name, out var fsm) || fsm == null) return;
        var wait = fsm.FsmStates.First(s => s.Name == VinePods.Sizzle).Actions.OfType<Wait>().First();
        var timer = Traverse.Create(wait).Field<float>("timer");
        switch (VinePods.On(fsm.ActiveStateName, timer.Value)) {
            case VinePods.Does.Starts: fsm.SendEvent("SIZZLE"); break;
            case VinePods.Does.StartsAgain: timer.Value = 0f; break;
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
