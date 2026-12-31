using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Api.Client;
using UnityEngine;
using UnityEngine.Audio;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends, NOTES 4255) What a player dead for good is on the others' screens: nothing. Not drawn,
/// not named, no marker, no place on the map, no revive offered. And what stays right on the dead player's own screen where
/// a story scene is played by others.
/// </summary>
internal static class GhostSights {
    private static readonly HashSet<ushort> Hidden = new();
    private static readonly AccessTools.FieldRef<HeroLight, SpriteRenderer> GlowOf =
        AccessTools.FieldRefAccess<HeroLight, SpriteRenderer>("spriteRenderer");
    private static readonly AccessTools.FieldRef<HeroLight, SpriteRenderer> DonutOf =
        AccessTools.FieldRefAccess<HeroLight, SpriteRenderer>("heroLightDonut");

    /// <summary>Whether all of this is on. Not inlined: a twin switches it off (then false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shows() => true;

    public static void Apply(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(ClientAddon).Assembly.GetType("SSMP.Game.Client.MapManager"), "TryGetMapPosition"),
            postfix: new HarmonyMethod(typeof(GhostSights), nameof(MapPostfix)));

    /// <summary>Whether that player is a ghost whom nobody sees.</summary>
    public static bool Unseen(ushort player) => Ghosts.Is(player) && Shows();

    /// <summary>Whether that player is the friend this game's ghost watches: its camera is on them, so no marker.
    /// Not inlined: a twin switches it off (then false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool OnCamera(ushort player) => Ghosts.Here && Ghosts.Watched == player && Shows();

    /// <summary>Every frame: a ghost's copy is off as a whole, its drawing, name, sounds and boxes.</summary>
    public static void Tick(IClientManager client) {
        if (!Ghosts.Any && Hidden.Count == 0) return;
        foreach (var player in client.Players) {
            var unseen = Unseen(player.Id);
            if (unseen) Hidden.Add(player.Id);
            else if (!Hidden.Remove(player.Id)) continue;
            if (player.IsInLocalScene && player.PlayerContainer is { } copy && copy) copy.SetActive(!unseen);
        }
    }

    /// <summary>Whether that part of the hero is the light round it or the dark at the screen's edge: a ghost's own hero
    /// is hidden, and these stay on the friend it watches, or a dark room is black for it.</summary>
    public static bool Lights(HeroController hero, Renderer part) => Shows() && (part == hero.vignette ||
        hero.heroLight is { } light && light && (part == GlowOf(light) || part == DonutOf(light)));

    /// <summary>A ghost has no place on the others' maps: its own game tells none.</summary>
    private static void MapPostfix(ref bool __result) => __result &= !(Ghosts.Here && Shows());

    /// <summary>Another player's story scene goes to a state here. The ghost is left out of it, so its room kept the light
    /// and the sound from before the scene, and its camera the scene's own locks: it takes these from each state, and
    /// nothing else. A lock let go after a delay is let go at once.</summary>
    public static void SceneState(PlayMakerFSM scene, string state) {
        if (!Ghosts.Here || !Shows() || scene.FsmStates.FirstOrDefault(s => s.Name == state) is not { } at) return;
        foreach (var action in at.Actions) {
            if (!action.Enabled) continue;
            if (action is SetDarknessLevel { SetLevel.IsNone: false } light) DarknessRegion.SetDarknessLevel(light.SetLevel.Value);
            if (action is TransitionToAudioSnapshot { snapshot.Value: AudioMixerSnapshot sound } to) sound.TransitionTo(to.transitionTime.Value);
            if (action is ActivateGameObject one) Lock(scene, one.gameObject, one.activate.Value);
            if (action is ActivateGameObjectDelay late) Lock(scene, late.gameObject, late.activate.Value);
        }
    }

    private static void Lock(PlayMakerFSM scene, FsmOwnerDefault target, bool on) {
        if (scene.Fsm.GetOwnerDefaultTarget(target) is { } area && area && area.TryGetComponent<CameraLockArea>(out _)) area.SetActive(on);
    }
}
