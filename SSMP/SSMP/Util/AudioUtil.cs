using System;
using GlobalSettings;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Util;

/// <summary>
/// Static class proving utilities regarding audio.
/// </summary>
internal static class AudioUtil {
    /// <summary>
    /// Get an audio source relative to the given GameObject.
    /// </summary>
    /// <param name="gameObject">The GameObject to get an audio source relative to.</param>
    /// <returns>The instantiated audio source component.</returns>
    public static AudioSource GetAudioSourceObject(GameObject gameObject) {
        var prefab = Audio.DefaultAudioSourcePrefab;
        if (prefab == null) {
            throw new Exception("DefaultAudioSourcePrefab is null, cannot spawn audio source");
        }

        return prefab.Spawn(gameObject.transform.position);
    }

    /// <summary>(coop) A source of this game's own hero made on another player's copy, heard from where the copy is.</summary>
    public static AudioSource HeardFrom(AudioSource source, GameObject playerObject) {
        var made = new GameObject($"{source.gameObject.name} SSMP Copy");
        made.transform.SetParent(playerObject.transform, false);
        var copy = made.AddComponent<AudioSource>();
        copy.playOnAwake = false;
        copy.clip = source.clip;
        copy.loop = source.loop;
        copy.pitch = source.pitch;
        copy.outputAudioMixerGroup = source.outputAudioMixerGroup;
        if (Audio.DefaultAudioSourcePrefab is { } heard) {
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

        return copy;
    }

    /// <summary>
    /// Play the given audio event positionally at the given player object's position with a random clip from the
    /// random audio clip action. And destroy it after it is done playing.
    /// </summary>
    /// <param name="playAudioEvent">The PlayAudioEvent instance from an FSM.</param>
    /// <param name="getRandomAudioClipFromTable">The action to get a random audio clip from.</param>
    /// <param name="playerObject">The player object to play the audio at.</param>
    public static void PlayAudio(
        PlayAudioEvent playAudioEvent,
        GetRandomAudioClipFromTable getRandomAudioClipFromTable,
        GameObject playerObject
    ) {
        var randomAudioClipTable = getRandomAudioClipFromTable.Table.value as RandomAudioClipTable;
        if (randomAudioClipTable == null) {
            Logger.Warn("Random audio clip table is null");
            return;
        }

        var audioClip = randomAudioClipTable.SelectClip(getRandomAudioClipFromTable.ForcePlay.value);
        
        PlayAudioEventWithClipAtPlayerObject(playAudioEvent, audioClip, playerObject);
    }

    /// <summary>
    /// Play the given audio event positionally at the given player object's position. And destroy it after it is done
    /// playing.
    /// </summary>
    /// <param name="playAudioEvent">The PlayAudioEvent instance from an FSM.</param>
    /// <param name="playerObject">The player object to play the audio at.</param>
    public static void PlayAudio(PlayAudioEvent playAudioEvent, GameObject playerObject) {
        var audioClip = playAudioEvent.audioClip.value as AudioClip;
        if (audioClip == null) {
            Logger.Warn("Audio clip for PlayAudioEvent is null");
            return;
        }
        
        PlayAudioEventWithClipAtPlayerObject(playAudioEvent, audioClip, playerObject);
    }

    /// <summary>
    /// Play the given audio event positionally at the given player object's position with the given audio clip.
    /// And destroy it after it is done playing.
    /// </summary>
    /// <param name="playAudioEvent">The PlayAudioEvent instance from an FSM.</param>
    /// <param name="audioClip">The audio clip to play.</param>
    /// <param name="playerObject">The player object to play the audio at.</param>
    private static void PlayAudioEventWithClipAtPlayerObject(
        PlayAudioEvent playAudioEvent,
        AudioClip audioClip, 
        GameObject playerObject
    ) {
        var audioEvent = new AudioEvent {
            Clip = audioClip,
            PitchMin = playAudioEvent.pitchMin.value,
            PitchMax = playAudioEvent.pitchMax.value,
            Volume = playAudioEvent.volume.value
        };

        var position = playerObject.transform.position;

        if (playAudioEvent.audioPlayerPrefab.IsNone) {
            audioEvent.SpawnAndPlayOneShot(position);
        } else {
            audioEvent.SpawnAndPlayOneShot(
                playAudioEvent.audioPlayerPrefab.value as AudioSource, 
                position
            );
        }
    }

    /// <summary>
    /// (coop, 0.7.3) Play a clip with the event's pitch and volume at the given player object, from there: the event's own
    /// source can be a flat one (Audio Player Actor 2D), as loud from across the room.
    /// </summary>
    public static void PlayAudio(PlayAudioEvent playAudioEvent, AudioClip clip, GameObject playerObject) => new AudioEvent {
        Clip = clip,
        PitchMin = playAudioEvent.pitchMin.Value,
        PitchMax = playAudioEvent.pitchMax.Value,
        Volume = playAudioEvent.volume.Value
    }.SpawnAndPlayOneShot(playerObject.transform.position);

    /// <summary>
    /// Play a random audio clip from the given FSM action positionally at the given player object's position.
    /// </summary>
    /// <param name="playAudioClip">The action instance from an FSM.</param>
    /// <param name="playerObject">The player object to play the audio at.</param>
    public static void PlayAudio(
        PlayRandomAudioClipTableV2 playAudioClip,
        GameObject playerObject
    ) {
        var audioClipTable = playAudioClip.Table.value as RandomAudioClipTable;
        if (audioClipTable == null) {
            Logger.Warn("Audio clip table for PlayRandomAudioClipTableV2 is null");
            return;
        }

        var position = playerObject.transform.position;

        if (playAudioClip.AudioPlayerPrefab.Value) {
            audioClipTable.SpawnAndPlayOneShot(
                playAudioClip.AudioPlayerPrefab.value as AudioSource, 
                position,
                playAudioClip.ForcePlay.value
            );
        } else {
            audioClipTable.SpawnAndPlayOneShot(position, playAudioClip.ForcePlay.value);
        }
    }

    /// <summary>
    /// Play a random audio clip from the given FSM action positionally at the given player object's position.
    /// </summary>
    /// <param name="playAudioClip">The action instance from an FSM.</param>
    /// <param name="playerObject">The player object to play the audio at.</param>
    public static void PlayAudio(
        PlayRandomAudioClipTableV3 playAudioClip,
        GameObject playerObject
    ) {
        var audioClipTable = playAudioClip.Table.value as RandomAudioClipTable;
        if (audioClipTable == null) {
            Logger.Warn("Audio clip table for PlayRandomAudioClipTableV3 is null");
            return;
        }

        var position = playerObject.transform.position;

        if (playAudioClip.AudioPlayerPrefab.Value) {
            audioClipTable.SpawnAndPlayOneShot(
                playAudioClip.AudioPlayerPrefab.value as AudioSource,
                position,
                playAudioClip.ForcePlay.value
            );
        } else {
            audioClipTable.SpawnAndPlayOneShot(position, playAudioClip.ForcePlay.value);
        }
    }

    /// <summary>
    /// Play a random audio clip from the given FSM action positionally at the given player object's position.
    /// </summary>
    /// <param name="playAudioClip">The action instance from an FSM.</param>
    /// <param name="playerObject">The player object to play the audio at.</param>
    public static void PlayAudio(
        PlayRandomAudioClipTable playAudioClip,
        GameObject playerObject
    ) {
        var audioClipTable = playAudioClip.Table.value as RandomAudioClipTable;
        if (audioClipTable == null) {
            Logger.Warn("Audio clip table for PlayRandomAudioClipTableV2 is null");
            return;
        }

        var position = playerObject.transform.position;

        if (playAudioClip.AudioPlayerPrefab.Value) {
            audioClipTable.SpawnAndPlayOneShot(
                playAudioClip.AudioPlayerPrefab.value as AudioSource,
                position
            );
        } else {
            audioClipTable.SpawnAndPlayOneShot(position);
        }
    }

    /// <summary>
    /// Play the audio from a <see cref="AudioPlayerOneShotSingle"/> action relative to the given player object.
    /// </summary>
    /// <param name="action">The audio player action.</param>
    /// <param name="playerObject">The game object for the player.</param>
    /// <param name="pitch">(coop, 0.7.2) That player's pitch, where the action reads this player's own variable.</param>
    public static void PlayAudio(
        AudioPlayerOneShotSingle action,
        GameObject playerObject,
        float? pitch = null
    ) {
        var clip = action.audioClip.value as AudioClip;
        if (clip == null) {
            return;
        }

        var audioSource = GetAudioSourceObject(playerObject);

        audioSource.pitch = pitch ?? UnityEngine.Random.Range(action.pitchMin.value, action.pitchMax.value);
        audioSource.volume = action.volume.value;
        
        audioSource.PlayOneShot(clip);
    }

    /// <summary>
    /// Play the audio from a <see cref="PlayAudioEventRandom"/> action relative to the given player object.
    /// </summary>
    /// <param name="action">The audio player action.</param>
    /// <param name="playerObject">The game object for the player.</param>
    public static void PlayAudio(
        PlayAudioEventRandom action,
        GameObject playerObject
    ) {
        var clips = action.audioClipsArray;
        if (clips == null || clips.Length == 0) {
            return;
        }

        var audioSource = GetAudioSourceObject(playerObject);

        audioSource.pitch = UnityEngine.Random.Range(action.pitchMin.value, action.pitchMax.value);
        audioSource.volume = action.volume.value;

        audioSource.PlayOneShot(clips.GetRandomElement());
    }

    /// <summary>
    /// Play the given audio event positionally at the given player object's position with the given audio clip.
    /// And destroy it after it is done playing.
    /// </summary>
    /// <param name="audioClip">The audio clip to play.</param>
    /// <param name="playerObject">The player object to play the audio at.</param>
    public static void PlayAudio(
        AudioClip audioClip,
        GameObject playerObject
    ) {
        var audioEvent = new AudioEvent {
            Clip = audioClip,
            PitchMin = 1,
            PitchMax = 1,
            Volume = 1
        };

        var position = playerObject.transform.position;

        audioEvent.SpawnAndPlayOneShot(position);
    }
}
