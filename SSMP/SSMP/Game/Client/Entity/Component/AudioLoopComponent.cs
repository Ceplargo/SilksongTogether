using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component starts and stops an entity's looping sounds on its copy as the scene host's start and stop: loops that
/// a component of the entity's own plays (a Crawler's or a Walker's walk and run loops, which SSMP takes off copies), so
/// no copied action plays them. The friend heard none of the walking enemies' loops (the Fields Goombas' run loop: 69 of
/// 69 missing at the Ant Trapper; the Dock Foremen's shield dockworkers'). (coop, 0.3.21) Each playing loop's clip goes
/// with it, and the copy's source takes it: a clip set in a state no copy runs (the pilgrims' Walk sets their idle voice)
/// was never set on the copy, which looped its prefab's (Bone_07's Pilgrim 01 sang P1_sing to the host's
/// P2_idle_loop_01).
internal class AudioLoopComponent : EntityComponent {
    /// <summary>(coop) The loaded clips by name, for a copy's loop to take the scene host's.</summary>
    private static readonly ByName<AudioClip> Clips = new(Resources.FindObjectsOfTypeAll<AudioClip>, clip => clip.name,
        clip => clip != null);

    /// <summary>(0.3.22) Clips holds no clip past its room: each scene change forgets them (a dictionary clear, no scan;
    /// the next unknown name scans once, as before). Holding every loaded clip kept their native audio memory for the
    /// session.</summary>
    static AudioLoopComponent() {
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, _) => Clips.Clear();
    }

    /// <summary>The sound sources on the host object, in hierarchy order.</summary>
    private readonly AudioSource[] _hostSources;

    /// <summary>The sound sources on the client clone, in hierarchy order.</summary>
    private readonly AudioSource[] _clientSources;

    /// <summary>Whether each host source last played a loop, as last sent.</summary>
    private readonly bool[] _lastPlaying;

    /// <summary>(coop) The clip each host source last played a loop of, as last sent ("" for none).</summary>
    private readonly string[] _lastClips;

    /// <summary>(coop) The clip object each host source held at the last update, so its name (Unity's Object.name makes
    /// a new string on each read) is read only when the clip changes.</summary>
    private readonly AudioClip?[] _lastClipObjects;
    private readonly LoopStarts[] _sourceStarts;

    /// <summary>(coop, 0.7 hits) Whether each host source plays its loop or only a voice, by its position's moves.</summary>
    private readonly LoopMoves[] _hostMoves;

    /// <summary>(coop, 0.7 hits) What each copy source is watched for (Watch): a stop, a start, or nothing.</summary>
    private readonly Watched[] _watched;

    private enum Watched : byte { Nothing, Stop, Start }

    /// <summary>(coop) The starts on the client clone's sources, for when the copy last played each (none for a source
    /// the clone lacks).</summary>
    private readonly LoopStarts?[] _copyStarts;
    private readonly uint[] _lastSentStarts;
    private readonly uint[] _lastReceivedStarts;
    private readonly bool[] _lastReceivedPlaying;
    /// <summary>(coop, 0.7 sounds B) The copy's sources whose own random pick is off: they play their loop alone.</summary>
    private readonly bool[] _loopOnly;
    private ushort _order;
    private int _lastOrder = -1;

    /// <summary>
    /// Whether the loops were sent once: the first update sends them all, so a copy made while a loop already plays (and
    /// a game that enters later, from the server's last data) starts it.
    /// </summary>
    private bool _sent;

    public AudioLoopComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        AudioSource[] hostSources,
        AudioSource[] clientSources
    ) : base(netClient, entityId, gameObject) {
        _hostSources = hostSources;
        _clientSources = clientSources;
        _lastPlaying = new bool[hostSources.Length];
        _hostMoves = hostSources.Select(_ => new LoopMoves()).ToArray();
        _watched = new Watched[clientSources.Length];
        _lastClips = hostSources.Select(ClipName).ToArray();
        _lastClipObjects = hostSources.Select(source => source != null ? source.clip : null).ToArray();
        _sourceStarts = hostSources.Select(LoopStarts.Watch).ToArray();
        _copyStarts = LoopStarts.WatchCopies(clientSources);
        _lastSentStarts = new uint[hostSources.Length];
        _lastReceivedStarts = new uint[clientSources.Length];
        _lastReceivedPlaying = new bool[clientSources.Length];
        _loopOnly = clientSources.Select(LeavesPickToHost).ToArray();
    }

    /// <summary>
    /// (coop, 0.7 sounds B, NOTES 2745) Switch off the game's AudioLoopRandom on a copy's source, which the loop follow
    /// gives the scene host's clip: its Start picked a clip of the copy's own, so the Dock Flyers' clank started twice in
    /// the friend's game, and 29 of 221 kept the other clip. Only a source the follow pairs comes here: a thrown piece's
    /// (the Chef's Maggot Blob) keeps its pick, and so does the original, for a takeover. Returns whether it did.
    /// </summary>
    private static bool LeavesPickToHost(AudioSource? source) {
        if (source == null || source.GetComponent<AudioLoopRandom>() is not { } random || !FollowsPicks()) return false;
        random.enabled = false;
        source.loop = true;  // as its Start would
        return true;
    }

    /// <summary>Not inlined: loop_picks' twin skips it (a copy picks its own clip again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool FollowsPicks() => true;

    /// <summary>
    /// Whether the source plays its own looping clip: its position in that clip moves (a one-shot played on it makes it
    /// play without moving it: the Phantom's landing on her run loop's source started the loop in the friend's game;
    /// LoopMoves). Its position is read only from a clip: on any other sound resource Unity ignores it with a warning,
    /// which every frame flooded the scene host's log in a long session (16,000 a round). (coop, 0.7 hits) A source with
    /// neither has no loop: only voices sound on it (the Last Judge's Audio Loop Voice).
    /// </summary>
    private static bool PlaysLoop(AudioSource? source, AudioClip? clip, LoopMoves moves, float playedAt) {
        if (source == null) return false;
        var sounds = source.loop && source.isPlaying;
        return clip != null
            ? moves.Plays(sounds, source.timeSamples, playedAt, Time.unscaledTime)
            : sounds && source.resource != null;
    }

    /// <summary>(coop) The name of the clip a source holds, or "" for none.</summary>
    private static string ClipName(AudioSource? source) => source != null && source.clip != null ? source.clip.name : "";

    /// <summary>Send loop starts and stops, including a Play call while the same loop is already playing.</summary>
    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled) {
            return;
        }

        var changed = false;
        for (var i = 0; i < _hostSources.Length; i++) {
            var starts = _sourceStarts[i].Number;
            var clipObject = _hostSources[i] != null ? _hostSources[i].clip : null;
            var playing = PlaysLoop(_hostSources[i], clipObject, _hostMoves[i], _sourceStarts[i].PlayedAt);
            var clip = _lastClips[i];
            if (!ReferenceEquals(clipObject, _lastClipObjects[i])) {
                _lastClipObjects[i] = clipObject;
                clip = ClipName(_hostSources[i]);
            }
            if (playing != _lastPlaying[i] || clip != _lastClips[i] ||
                (playing && starts != _lastSentStarts[i])) {
                changed = true;
            }
            _lastPlaying[i] = playing;
            _lastSentStarts[i] = starts;
            _lastClips[i] = clip;
        }

        if (!changed && _sent) {
            return;
        }

        _sent = true;
        var data = new EntityNetworkData {
            Type = EntityComponentType.AudioLoop
        };
        data.Packet.Write(++_order);
        data.Packet.Write((byte) _lastPlaying.Length);
        for (var i = 0; i < _lastPlaying.Length; i++) {
            data.Packet.Write(_lastPlaying[i]);
            data.Packet.Write(_lastSentStarts[i]);
            data.Packet.Write(_lastClips[i]);
        }

        SendData(data);
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
        _sent = false;
        foreach (var moves in _hostMoves) moves.Reset();
        System.Array.Clear(_watched, 0, _watched.Length);
        if (KeepsLoops()) PlayCopysLoops();
    }

    /// <summary>
    /// (coop, 0.7.4, NOTES 4134) At a takeover, a loop the last scene host's game had playing goes on in the original. Its
    /// state is entered while the original is still switched off, where a source can't play, and a state that starts
    /// its loop once (a Bone Hunter Buzzer's Idle) then stayed silent for as long as it lasted.
    /// </summary>
    private void PlayCopysLoops() {
        for (var i = 0; i < _hostSources.Length && i < _lastReceivedPlaying.Length; i++) {
            var source = _hostSources[i];
            if (!_lastReceivedPlaying[i] || source == null || !source.isActiveAndEnabled || !source.loop ||
                source.isPlaying) continue;
            if (_clientSources[i] != null && _clientSources[i].clip != null) source.clip = _clientSources[i].clip;
            source.Play();
        }
    }

    /// <summary>Not inlined: loop_takeover's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsLoops() => true;

    public override void InitializeClient(uint sceneHostEpoch) {
        _lastOrder = -1;
        System.Array.Clear(_lastReceivedStarts, 0, _lastReceivedStarts.Length);
        System.Array.Clear(_lastReceivedPlaying, 0, _lastReceivedPlaying.Length);
        System.Array.Clear(_watched, 0, _watched.Length);
    }

    /// <summary>The copy's loops start or stop as the host's did; a source that loops nothing is left alone.</summary>
    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var order = data.Packet.ReadUShort();
        if (UpdateOrder.IsStale(order, _lastOrder)) {
            return;
        }
        _lastOrder = order;
        var length = data.Packet.ReadByte();
        for (var i = 0; i < length; i++) {
            var playing = data.Packet.ReadBool();
            var starts = data.Packet.ReadUInt();
            var clip = data.Packet.ReadString();
            if (!FollowsLoops() || i >= _clientSources.Length) {
                continue;
            }

            var previous = _lastReceivedStarts[i];
            _lastReceivedStarts[i] = starts;
            var wasReportedPlaying = _lastReceivedPlaying[i];
            _lastReceivedPlaying[i] = playing;

            // Unity's null: a source destroyed since the copy was made (a pattern match would not see it, and the throw
            // would drop the rest of the entity's data)
            var source = _clientSources[i];
            if (source == null || !source.loop) {
                continue;
            }

            // (coop, 0.7.1 sounds B, NOTES 3115) a source the copy's own setup switched off while the scene host's plays
            var holder = source.gameObject;
            if (playing && !holder.activeSelf && LoopStarts.WakesSource(playing, holder.activeSelf,
                    holder.transform.parent != null && holder.transform.parent.gameObject.activeInHierarchy,
                    AudioOnly(holder))) {
                holder.SetActive(true);
            }

            if (LoopStarts.TakesSilentClip(playing, source.isPlaying, clip, ClipName(source)) && FollowsLoopClips() &&
                Clips.Find(clip) is { } silent) {
                source.clip = silent;
                continue;
            }

            // the scene host's loop plays another clip: the copy takes it and plays it from its start
            if (playing && clip.Length > 0 && clip != ClipName(source) && FollowsLoopClips() &&
                Clips.Find(clip) is { } found) {
                source.clip = found;
                source.Play();
                continue;
            }

            // (coop, 0.7 hits) no loop to start or stop, only voices; or a start or a stop still watched for
            if ((source.clip == null && source.resource == null) || LoopMoves.KeepsWatch(playing, _watched[i] == Watched.Start, _watched[i] == Watched.Stop)) {
                continue;
            }

            // a position is read only from a clip: on any other sound resource Unity ignores it with a warning;
            // (coop, 0.3.21) a loop the copy itself played in the last LoopStarts.StartS has not moved yet (a source the
            // clone lacks was skipped above, so its starts are there)
            var justStarted = LoopStarts.JustStarted(_copyStarts[i]!.PlayedAt, Time.unscaledTime);
            var moves = source.clip == null || source.timeSamples > 0 || justStarted;
            var looping = LoopStarts.CopyLoops(source.isPlaying, moves, wasReportedPlaying, _loopOnly[i]);
            var ownStart = _copyStarts[i]!.OwnStart(Time.unscaledTime);
            var stops = LoopStarts.StopsLoop(playing, source.isPlaying, wasReportedPlaying, justStarted);
            var watched = Watched.Nothing;
            if (LoopStarts.NeedsPlay(playing, looping, previous, starts, wasReportedPlaying, ownStart)) {
                source.Play();
                _copyStarts[i]!.Followed(Time.unscaledTime);
            } else if (stops) {
                if (source.clip != null && !LoopMoves.SureLoop(source.timeSamples, wasReportedPlaying)) {
                    watched = Watched.Stop;
                } else {
                    source.Stop();
                    _copyStarts[i]!.Stopped();
                }
            } else if (playing && source.clip != null &&
                       LoopMoves.UnsureStart(looping, wasReportedPlaying, justStarted)) {
                watched = Watched.Start;
            }

            if (watched == _watched[i]) continue;
            _watched[i] = watched;
            if (watched != Watched.Nothing) MonoBehaviourUtil.Instance.StartCoroutine(Watch(i, source, watched));
        }
    }

    /// <summary>
    /// (coop, 0.7 hits, NOTES 2681) A copy's source sounds and its loop is not sure to play: for LoopMoves.WatchS its
    /// position tells. The scene host's stop then stops it only if its loop moves (a Stop also ends the voice on it: the
    /// friend lost 1,694 voices in 4,754 recorded rows), and the scene host's start plays its loop if it does not. A new
    /// report, or a Play of the copy's own, ends the watch.
    /// </summary>
    private IEnumerator Watch(int i, AudioSource source, Watched watched) {
        var starts = _copyStarts[i]!;
        var from = source.timeSamples;
        var at = Time.unscaledTime;
        var number = starts.Number;
        var moved = false;
        // (0.7 sounds B, NOTES 2749) timed from the next frame: a long one (0.5 s) held the whole watch, and no stop came
        var awake = float.PositiveInfinity;
        while (!moved && LoopMoves.Watches(awake, starts.PlayedAt, Time.unscaledTime)) {
            yield return null;
            awake = Mathf.Min(awake, Time.unscaledTime);
            if (_watched[i] != watched) yield break;
            if (source == null || source.clip == null || starts.PlayedSince(number, at)) {
                _watched[i] = Watched.Nothing;
                yield break;
            }

            if (!source.isPlaying) break;
            moved = LoopMoves.Moved(from, source.timeSamples);
        }

        _watched[i] = Watched.Nothing;
        if (watched == Watched.Stop && moved) {
            source.Stop();
            starts.Stopped();
        } else if (watched == Watched.Start && !moved) {
            source.Play();
            starts.Followed(Time.unscaledTime);
        }
    }

    /// <summary>(coop, 0.7.1 sounds B) An object with nothing on it but its sound, and nothing under it: switching it on
    /// shows or hits nothing.</summary>
    private static bool AudioOnly(GameObject holder) => holder.transform.childCount == 0 &&
        holder.GetComponents<UnityEngine.Component>().All(c => c is Transform or AudioSource or AudioLoopRandom);

    /// <summary>Whether a copy's loops follow the host's. Not inlined: the enemy_loops check's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool FollowsLoops() => true;

    /// <summary>(coop) Whether a copy's loops take the scene host's clip. Not inlined: delayed_voice's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool FollowsLoopClips() => true;

    /// <inheritdoc />
    public override void Destroy() {
    }
}
