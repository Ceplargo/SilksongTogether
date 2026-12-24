using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Fsm;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.1) The sounds of another player's tools of the hero's tool FSM: the Silkshots, the Rosary Cannon, the
/// Voltvessels, Delver's Drill, Flintslate and the two Phials. Each state of those tools that plays or stops a sound is
/// sent as its index when it starts; the other games play that state's sounds from their own copy of the same FSM, at
/// that player: its one-shots, Hornet's voice, and its loops (the Cannon's fire, the Drill's) on copies of their sources
/// on that player, stopped by the state that stops them, by the next state for a loop that plays in its state only, or
/// when that player's tool pose ends (a lost stop would leave a loop on).
/// </summary>
internal class ToolSounds : BaseAttackTool {
    private const string Hook = "SSMP tool sounds";

    /// <summary>The states of the ten tools (the Snare Setter aside), and the cancel that stops their loops.</summary>
    internal static readonly string[] Tools =
        ["Syringe", "Screw", "Start Ground Impact", "Start Enemy Impact", "Flint", "RC ", "Shoot", "WebShot", "Ex ",
         "Extracting", "End Extract", "LR ", "Cancel?", "Snare ", "Cartridge"];

    /// <summary>Each player's copies of the loops' sources, by their original's name.</summary>
    private static readonly Dictionary<GameObject, Dictionary<string, AudioSource>> Loops = new();

    /// <summary>Each player's loops that play in their state only.</summary>
    private static readonly Dictionary<GameObject, List<AudioSource>> InState = new();

    /// <summary>The twin's switch (tool_sounds): false sends no sound.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Sends() => true;

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() => [];

    private static bool Sounds(FsmStateAction action) => action.Enabled && action is PlayAudioEvent or PlayAudioEventBase
        or PlayRandomAudioClipTable or PlayRandomAudioClipTableV2 or PlayRandomAudioClipTableV3
        or AudioPlayerOneShotSingleV2 or AudioPlaySimple or AudioPlayV2 or AudioPlayInState or AudioStop or AudioStopV2;

    internal static readonly AccessTools.FieldRef<RandomAudioClipTable, AudioClip?> LastPick =
        AccessTools.FieldRefAccess<RandomAudioClipTable, AudioClip?>("previousClip");

    /// <summary>
    /// Sends each of those states that plays or stops a sound as it starts: its index, then which of its voice tables
    /// played (one bit each: a table picks nothing at random, or while it cools down, so each game would pick apart).
    /// A table's last pick is cleared as the state starts and read at the frame's end; one it never made is put back.
    /// </summary>
    public static void HookStates(PlayMakerFSM toolsFsm, Action<byte[]> send) {
        var states = toolsFsm.FsmStates;
        for (var i = 0; i < states.Length; i++) {
            if (!Tools.Any(states[i].Name.StartsWith) || !states[i].Actions.Any(Sounds)) continue;
            var index = i;
            var tables = states[i].Actions.OfType<PlayRandomAudioClipTable>().Take(8).ToArray();
            FsmStateActionInjector.Inject(states[i], _ => {
                if (!Sends()) return;
                var before = tables.Select(t => t.Table.Value is RandomAudioClipTable table ? Clear(table) : null).ToArray();
                MonoBehaviourUtil.Instance.StartCoroutine(SendPicks(index, tables, before, send));
            }, 0, Hook);
        }
    }

    private static AudioClip? Clear(RandomAudioClipTable table) {
        var before = LastPick(table);
        LastPick(table) = null;
        return before;
    }

    private static IEnumerator SendPicks(int index, PlayRandomAudioClipTable[] tables, AudioClip?[] before,
        Action<byte[]> send) {
        yield return new WaitForEndOfFrame();
        byte picked = 0;
        for (var k = 0; k < tables.Length; k++) {
            if (tables[k].Table.Value is not RandomAudioClipTable table) continue;
            if (LastPick(table) != null) picked |= (byte) (1 << k);
            else LastPick(table) = before[k];
        }
        send([(byte) (index & 0xff), (byte) (index >> 8), picked]);
    }

    /// <summary>Stops a player's loops: its tool pose ended (ToolPose).</summary>
    public static void StopLoops(GameObject playerObject) {
        if (!Loops.TryGetValue(playerObject, out var loops)) return;
        foreach (var source in loops.Values) {
            if (source) source.Stop();
        }
    }

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (effectInfo is not { Length: 3 } || !HeroController.instance) return;
        var fsm = HeroController.instance.toolsFSM;
        var index = effectInfo[0] | effectInfo[1] << 8;
        var tables = fsm.FsmStates[index].Actions.OfType<PlayRandomAudioClipTable>().ToList(); // as its sender counts them
        if (fsm == null || index >= fsm.FsmStates.Length) return;

        if (InState.TryGetValue(playerObject, out var running)) {
            foreach (var source in running) {
                if (source) source.Stop();
            }
            running.Clear();
        }

        var position = playerObject.transform.position;
        foreach (var action in fsm.FsmStates[index].Actions) {
            if (!action.Enabled) continue;
            switch (action) {
                case PlayAudioEvent play:
                    AudioUtil.PlayAudio(play, playerObject);
                    break;
                case PlayAudioEventRandom play:
                    AudioUtil.PlayAudio(play, playerObject);
                    break;
                case PlayAudioEventRandomBool play:
                    if (play.doPlay.Value && play.audioClips.Values is { Length: > 0 } clips) {
                        OneShot(clips[Random.Range(0, clips.Length)] as AudioClip, play, position);
                    }
                    break;
                case PlayAudioEventDelayed play:
                    OneShot(play.audioClip.Value as AudioClip, play, position);
                    break;
                case PlayRandomAudioClipTable play:
                    // as its game's table picked: a pick there plays here whatever this table's chance or cooldown
                    if (tables.IndexOf(play) is var bit and < 8 && (effectInfo[2] & 1 << bit) != 0 && play.Table.Value is RandomAudioClipTable picks) {
                        if (play.AudioPlayerPrefab.Value is AudioSource prefab) picks.SpawnAndPlayOneShot(prefab, position, true);
                        else picks.SpawnAndPlayOneShot(position, true);
                    }
                    break;
                case PlayRandomAudioClipTableV2 play:
                    AudioUtil.PlayAudio(play, playerObject);
                    break;
                case PlayRandomAudioClipTableV3 play:
                    AudioUtil.PlayAudio(play, playerObject);
                    break;
                case AudioPlayerOneShotSingleV2 play when play.audioClip.Value is AudioClip clip:
                    new AudioEvent {
                        Clip = clip, PitchMin = play.pitchMin.Value, PitchMax = play.pitchMax.Value, Volume = play.volume.Value
                    }.SpawnAndPlayOneShot(position);
                    break;
                case AudioPlaySimple play:
                    Start(Loop(fsm, play.gameObject, playerObject), play.volume.Value, play.oneShotClip.Value as AudioClip, true);
                    break;
                case AudioPlayV2 play:
                    Start(Loop(fsm, play.gameObject, playerObject), play.volume.Value, play.oneShotClip.Value as AudioClip, true);
                    break;
                case AudioPlayInState play when Loop(fsm, play.gameObject, playerObject) is { } source:
                    Start(source, play.volume.Value, null, false);
                    if (!InState.TryGetValue(playerObject, out running)) InState[playerObject] = running = [];
                    running.Add(source);
                    break;
                case AudioStop stop:
                    Loop(fsm, stop.gameObject, playerObject, false)?.Stop();
                    break;
                case AudioStopV2 stop:
                    Loop(fsm, stop.gameObject, playerObject, false)?.Stop();
                    break;
            }
        }
    }

    private static void OneShot(AudioClip? clip, PlayAudioEventBase play, Vector3 position) {
        if (clip == null) return;
        new AudioEvent {
            Clip = clip, PitchMin = play.pitchMin.Value, PitchMax = play.pitchMax.Value, Volume = play.volume.Value
        }.SpawnAndPlayOneShot(position);
    }

    /// <param name="keeps">As AudioPlaySimple: a loop already playing goes on (the Cannon's fire, entered each shot).</param>
    private static void Start(AudioSource? source, float volume, AudioClip? oneShot, bool keeps) {
        if (source == null) return;
        source.volume = volume;
        if (oneShot != null) source.PlayOneShot(oneShot);
        else if (!keeps || !source.isPlaying) source.Play();
    }

    /// <summary>
    /// This player's copy of a source of this game's own hero (the state's target), made on the player as SSMP's other
    /// sounds of a player are: heard from where it is.
    /// </summary>
    private static AudioSource? Loop(PlayMakerFSM fsm, FsmOwnerDefault target, GameObject playerObject, bool make = true) {
        var original = fsm.Fsm.GetOwnerDefaultTarget(target);
        if (original == null || !original.TryGetComponent<AudioSource>(out var source)) return null;
        if (!Loops.TryGetValue(playerObject, out var loops)) Loops[playerObject] = loops = new();
        if (loops.TryGetValue(original.name, out var copy) && copy) return copy;
        if (!make) return null;

        var made = new GameObject($"{original.name} SSMP Copy");
        made.transform.SetParent(playerObject.transform, false);
        copy = made.AddComponent<AudioSource>();
        copy.playOnAwake = false;
        copy.clip = source.clip;
        copy.loop = source.loop;
        copy.pitch = source.pitch;
        copy.outputAudioMixerGroup = source.outputAudioMixerGroup;
        if (GlobalSettings.Audio.DefaultAudioSourcePrefab is { } heard) {
            copy.spatialBlend = heard.spatialBlend;
            copy.rolloffMode = heard.rolloffMode;
            copy.minDistance = heard.minDistance;
            copy.maxDistance = heard.maxDistance;
            copy.dopplerLevel = heard.dopplerLevel;
            copy.spread = heard.spread;
            if (heard.rolloffMode == AudioRolloffMode.Custom) {
                copy.SetCustomCurve(AudioSourceCurveType.CustomRolloff, heard.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }
        }
        return loops[original.name] = copy;
    }
}
