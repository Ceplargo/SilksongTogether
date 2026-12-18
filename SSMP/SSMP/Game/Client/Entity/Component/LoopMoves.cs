using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits, NOTES 2681) Whether a looping sound source plays its loop, or only a one-shot sounds on it: Unity
/// says "playing" for both, and only the loop moves the source's position in its clip. A position above 0 alone does not
/// tell: a source nothing plays keeps the one RandomAudioStartPosition gave it, or the one a pause left. Unity-free.
/// </summary>
internal sealed class LoopMoves {
    /// <summary>(coop) Read the scene host's source each frame, playing or not: whether it plays its loop.</summary>
    /// <param name="sounds">It loops, and something sounds on it.</param>
    /// <param name="position">Its position in its clip, in samples.</param>
    /// <param name="playedAt">When a Play last started its loop (LoopStarts.PlayedAt).</param>
    /// <param name="now">Time.unscaledTime.</param>
    public bool Plays(bool sounds, int position, float playedAt, float now) {
        if (!SeesMoves()) return _before = sounds && (_before || position > 0);

        // at the first read a position above 0 may be a loop's that already plays: it counts till its next move is due
        if (position > 0 && (_position < 0 || position != _position)) {
            _moves += _position < 0 ? 0 : 1;
            _movedAt = now;
        }
        _position = position;
        if (!sounds) {
            _moves = 0;
            _movedAt = float.NegativeInfinity;
            _zeroAt = float.PositiveInfinity;
            return _plays = false;
        }

        // (0.7 sounds B) at 0 longer than a loop takes to start: stopped for the voice that sounds (EndsAtZero)
        if (position > 0) _zeroAt = float.PositiveInfinity;
        else if (float.IsPositiveInfinity(_zeroAt)) _zeroAt = now;
        else if (now - _zeroAt >= LoopStarts.StartS && EndsAtZero()) _moves = 0;

        // two moves make it a loop until it stops (a held position, a pitch of 0 and its wrap round to 0 are no stop);
        // one alone may be RandomAudioStartPosition's, set in the frame the enemy calls out
        return _plays = _moves >= 2
            || (position > 0 ? LoopStarts.JustStarted(System.Math.Max(playedAt, _movedAt), now)
                : _plays && playedAt >= _movedAt && LoopStarts.JustStarted(playedAt, now) && KeepsRestarts());
    }

    private int _position = -1;
    private int _moves;
    private float _movedAt = float.NegativeInfinity;
    private float _zeroAt = float.PositiveInfinity;
    private bool _before;
    private bool _plays;

    /// <summary>
    /// (coop, 0.7 sounds A, NOTES 2445) A playing loop back at 0 with a new Play since its last move was started again:
    /// it goes on. A Fields Goomba that turns under two moves after its run loop started from a random position sent a
    /// stop and a start, and the friend's copy went silent for 18 ms. Not inlined: loop_restarts+early skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsRestarts() => true;

    /// <summary>
    /// (coop, 0.7 sounds B) A loop stopped in the frame a voice starts on its source (AudioPlayRandomVoiceFromTable's
    /// stopPreviousSound: the Pilgrims' attack cry) never reads as silent, and counted as playing until the voice ended. A
    /// copy whose cry ended first, its pitch being its own, was told "playing" by the walk's report 1.3 s on and started the
    /// loop (Mosstown_01's Pilgrim 03 (1), 2026-11-17_012326-enemies-pair4). Not inlined: loop_cut+cry skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool EndsAtZero() => true;

    /// <summary>Not inlined: the loop_voices check's twin skips it (a voice on a source whose position stands above 0
    /// counts as its loop again, and the friend hears the loop).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SeesMoves() => true;

    /// <summary>(coop) Forget what was read: this game takes the room over, and its last read is an old one.</summary>
    public void Reset() {
        _position = -1;
        _moves = 0;
        _movedAt = float.NegativeInfinity;
        _zeroAt = float.PositiveInfinity;
        _before = false;
        _plays = false;
    }

    /// <summary>
    /// (coop) Whether a copy's source that sounds is sure to play its loop, so a stop of the scene host's stops it now. A
    /// stop ends every one-shot on the source with the loop, so otherwise its position is watched first (Moved).
    /// So is one whose random pick is off (AudioLoopComponent.LeavesPickToHost): an enemy may call out on it too.
    /// </summary>
    public static bool SureLoop(int position, bool wasReportedPlaying) =>
        (wasReportedPlaying && position > 0) || !SparesVoices();

    /// <summary>(coop) Whether a copy's source watched since then is watched still: WatchS, or as long as a loop played
    /// just before may take to start (LoopStarts.StartS).</summary>
    public static bool Watches(float since, float playedAt, float now) =>
        now - since < WatchS || LoopStarts.JustStarted(playedAt, now);

    /// <summary>
    /// (coop) Whether a copy's source taken for playing its loop is watched as the scene host's starts: only a voice may
    /// sound on it. Not once the host's was reported playing: its loop stopped for a voice in one frame still counts
    /// until that voice ends, and the copy would start the loop the host just stopped.
    /// </summary>
    public static bool UnsureStart(bool looping, bool wasReportedPlaying, bool justStarted) =>
        looping && !wasReportedPlaying && !justStarted && SparesVoices();

    /// <summary>
    /// (coop, 0.7 sounds B, NOTES 2749) Whether a report leaves a copy's source to its running watch: it says what the watch
    /// is for. Every report names all the enemy's sources, so its next sound, another source's, came as "not playing"
    /// again and ended the watch before the stop: the Pilgrims' walk loop ran on through their attack.
    /// </summary>
    public static bool KeepsWatch(bool playing, bool forStart, bool forStop) =>
        playing ? forStart : forStop && KeepsStop();

    /// <summary>Not inlined: loop_cut+report skips it (a second "not playing" ends the watch, and the loop runs on).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsStop() => true;

    /// <summary>Not inlined: the loop_voices check's twin skips it (a stop of the scene host's cuts a copy's voice).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SparesVoices() => true;

    /// <summary>(coop) How long a copy's source is watched for a move: a few audio steps of about 21 ms.</summary>
    public const float WatchS = 0.1f;

    /// <summary>(coop) Whether a watched copy's position shows its loop playing. Back at 0 is a stop, not a move.</summary>
    public static bool Moved(int from, int position) => position > 0 && position != from;
}
