using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

internal sealed class LoopStarts {
    // Weak keys let destroyed room sources go without retaining their Unity wrappers.
    private static readonly ConditionalWeakTable<object, LoopStarts> Sources = new();

    public uint Number { get; private set; }
    private bool _unclaimedPlay;

    /// <summary>(coop, 0.3.21) When a Play last started this source's loop (Time.unscaledTime), or never.</summary>
    public float PlayedAt { get; private set; } = float.NegativeInfinity;

    public static LoopStarts Watch(object source) => Sources.GetValue(source, _ => new LoopStarts());

    /// <summary>(coop, 0.3.21) Each copy source's starts, in its order; none for a source the clone lacks, which
    /// DamagePairs.Paired leaves null (Dock_09's Dock Guard Slasher: its Projectile's sound) and the loop follow
    /// skips.</summary>
    public static LoopStarts?[] WatchCopies(object?[] sources) =>
        sources.Select(source => source is null ? null : Watch(source)).ToArray();

    public static void Played(object source, float now) {
        if (Sources.TryGetValue(source, out var starts)) {
            starts.Number = unchecked(starts.Number + 1);
            starts._unclaimedPlay = true;
            starts.PlayedAt = now;
        }
    }

    public static void SentAction(object source) {
        if (Sources.TryGetValue(source, out var starts) && starts._unclaimedPlay && SkipsSentLoopStarts()) {
            // The reliable action already replays this Play; only other starts need the loop counter.
            starts.Number = unchecked(starts.Number - 1);
            starts._unclaimedPlay = false;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SkipsSentLoopStarts() => true;

    /// <summary>
    /// (coop, 0.7) A sent action's Play of a loop, made this frame (<paramref name="now"/>): AudioPlay, AudioPlaySimple and
    /// AudioPlayInState play their target's loop at once, and the copy's replay of the action plays it too. A state that
    /// stops its loop and plays it again in one frame (the Conchflies' Impact into Drill In, the Widow's charges, Sister
    /// Splinter's roars) counted a restart, so the friend's copy played it twice, once by the action and once by the loop
    /// follow (2026-12-02_063939-sweep-pair2, 2026-12-06_134936-sweep-pair4). A loop the action found already playing gets
    /// no Play: an earlier start of another's stays counted. Returns whether it took a Play back, which the action sends:
    /// the copy's replay restarts its loop on it even while it still plays (the Drillers' Drill In came to a copy whose
    /// Impact exit had not stopped it yet, so only the loop follow had restarted it).
    /// </summary>
    public static bool SentPlay(object source, float now) {
        if (!Sources.TryGetValue(source, out var starts) || starts.PlayedAt != now || !starts._unclaimedPlay) return false;
        SentAction(source);
        return true;
    }

    /// <summary>
    /// Whether the loop follow plays a copy's loop: it is not playing, or the scene host's started it again. (coop, 0.7
    /// sounds B) Not a restart while the copy's own start (justStarted: its replayed action's Play) is under StartS old:
    /// that is the same start, which the host's count reached after the action, OwnStartS at most (Coral_11's Drill In, twice 42 ms apart
    /// under lag, 2026-12-09_132801-sweep; StartedNow keeps the other order).
    /// </summary>
    public static bool NeedsPlay(bool playing, bool wasPlaying, uint previous, uint current, bool wasReportedPlaying,
        bool justStarted = false) =>
        playing && (!wasPlaying || (previous != current && FollowsLoopRestarts()
            && (wasReportedPlaying || !KeepsFirstLoopStart())
            && !(justStarted && WaitsForOwnStart())));

    /// <summary>(coop, 0.7 sounds B) How long a copy's own loop start stands against the host's count: the count came
    /// 42 and 226 ms after the action under lag (Coral_11 rematch, pages x and y, 2026-12-09).</summary>
    public const float OwnStartS = 0.5f;

    /// <summary>(coop, 0.7 hits, NOTES 2681) Whether the copy's own action started this loop under OwnStartS ago. The loop
    /// follow's start for an earlier start of the scene host's is not the copy's own: taken for one, each restart of the
    /// host's within 0.5 s was missed (Bone_East_02's Fields Goomba, 5 of 16 and 6 of 17; loop_restarts).</summary>
    public bool OwnStart(float now) => PlayedAt != FollowedAt && now - PlayedAt < OwnStartS;

    /// <summary>The switch the Coral_11 loop twin skips: the follow restarts a loop its copy just started.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WaitsForOwnStart() => true;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsFirstLoopStart() => true;

    /// <summary>
    /// (coop, 0.3.21) Whether a copy's source plays its loop: it plays and its clip moves, or the scene host's was playing
    /// as last sent. A one-shot on a stopped loop's source plays it without moving it: Bone_18's Pilgrim 05 lands with a
    /// one-shot on his walk loop's source, and a walk of the host's that began while the copy's land still sounded was
    /// taken for a loop already started, so the friend heard no walk (one of 11, 2026-11-10_143452-pair2).
    /// (coop, 0.7 sounds B, NOTES 2745) loopOnly: a source whose own random pick SSMP switched off plays nothing but its
    /// loop, which starts as it wakes, with no Play to mark it: still at its first sample, it is its loop.
    /// </summary>
    public static bool CopyLoops(bool isPlaying, bool moves, bool wasReportedPlaying, bool loopOnly = false) =>
        isPlaying && (moves || wasReportedPlaying || loopOnly || !SeesOneShots());

    /// <summary>Not inlined: the loop_oneshots check's twin skips it (a sounding source counts as its loop again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SeesOneShots() => true;

    /// <summary>
    /// (coop, 0.3.21) How long a loop a copy started itself counts as moving before its clip moves: Unity's audio
    /// starts a played clip a frame or two late, so a loop a copied FSM had just started (the beastflies' charge and
    /// fly loops, the Skull King's run loop) still stood at its first sample when the scene host's start came, and the
    /// loop follow played it again (loop_action_starts: 2 of 2 runs on ac947db, 2026-11-11).
    /// </summary>
    public const float StartS = 0.25f;

    /// <summary>(coop, 0.7) Whether a watched source's loop is still starting at <paramref name="now"/>: a copy's replayed
    /// action that the scene host's played restarts its loop only when the loop follow did not just start it.</summary>
    public static bool StartedNow(object source, float now) =>
        Sources.TryGetValue(source, out var starts) && JustStarted(starts.PlayedAt, now);

    /// <summary>(coop, 0.3.21) Whether a copy's loop played at <paramref name="playedAt"/> is still starting.</summary>
    public static bool JustStarted(float playedAt, float now) => now - playedAt < StartS;

    /// <summary>(coop, 0.7 sounds B) When the loop follow last started this copy source's loop for a start of the scene
    /// host's (Time.unscaledTime), or never.</summary>
    public float FollowedAt { get; private set; } = float.NegativeInfinity;

    /// <summary>(coop, 0.7 sounds B) The loop follow started this copy source's loop at <paramref name="now"/>.</summary>
    public void Followed(float now) => FollowedAt = now;

    /// <summary>
    /// (coop, 0.7 sounds B; the project's ruling of 2026-12-12, the other order of WaitsForOwnStart) Whether a
    /// copy's replayed SetAudioClip plays its loop: not when the clip stays, the loop plays and the loop follow started it
    /// in the last OwnStartS, for the same start of the scene host's the action came from. The action came 0.18 to 0.23 s
    /// after the follow under lag 50 and restarted Moorwing's idle loop, twice in the friend's game
    /// (2026-12-12_091209-sweep Greymoor_08 Rage Antic; 12 recorded Moorwing rows, Dec 9 to 12).
    /// </summary>
    public static bool ReplayPlaysLoop(object source, bool clipChanged, bool isPlaying, float now) =>
        clipChanged || !isPlaying || !Sources.TryGetValue(source, out var starts)
        || !(now - starts.FollowedAt < OwnStartS) || !PassesFollowedStart();

    /// <summary>Not inlined: the twin skips it (the replay restarts a loop the follow just started).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool PassesFollowedStart() => true;

    /// <summary>
    /// (coop, 0.7 sounds A, NOTES 2444) Whether a silent copy takes the clip the scene host's source holds while it plays
    /// no loop yet. A Dustroach picks its run loop's clip as it wakes; the host sent a clip only with its playing loop, so
    /// the copy's first run started its prefab's clip and the follow played the host's a frame or two later: two starts
    /// for the host's one (20 of 34 extra starts in 29 recorded rows). A copy that sounds is left alone.
    /// </summary>
    public static bool TakesSilentClip(bool playing, bool copySounds, string clip, string copyClip) =>
        !playing && !copySounds && clip.Length > 0 && clip != copyClip && FollowsSilentClips();

    /// <summary>Not inlined: loop_clips+silent skips it (a clip goes only with its playing loop again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool FollowsSilentClips() => true;

    /// <summary>
    /// (0.7 sounds B, NOTES 2749) Whether this source was played again since its count was number (at since): a copy's
    /// watch before a stop ends for such a Play, not for the follow's own one just before it in the same frame.
    /// </summary>
    public bool PlayedSince(uint number, float since) => CountsPlays() ? Number != number : PlayedAt >= since;

    /// <summary>Not inlined: loop_cut's twin skips it (the follow's own Play ends the watch, and the loop runs on).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CountsPlays() => true;

    /// <summary>(coop, 0.3.21) The loop follow stopped this source: a one-shot on it next is no loop start.</summary>
    public void Stopped() => PlayedAt = float.NegativeInfinity;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool FollowsLoopRestarts() => true;

    /// <summary>
    /// (coop, 0.7) Whether the loop follow stops a copy's loop the scene host's game reports not playing. A loop the
    /// copy started in the last StartS (justStarted: its replayed action's Play) that the host has not reported playing
    /// yet waits for that report: the host reports a loop once its clip moves, a frame or two after the Play the action
    /// was sent from, so the update that came with the action still said "not playing", and the follow stopped the loop
    /// and played it again on the next (the Conchflies' Loop Drill In and Sister Splinter's Audio Loop Flailing, an extra
    /// start in every order: probe 2026-12-06_152959-sweep-pair2). A stop the host reported (it was playing) stops at once.
    /// </summary>
    public static bool StopsLoop(bool playing, bool isPlaying, bool wasReportedPlaying, bool justStarted) =>
        !playing && isPlaying && (wasReportedPlaying || !justStarted || !WaitsForFirstReport());

    /// <summary>
    /// (coop, 0.7 sounds A, SSMP e7e4049) Whether a copied SetAudioSource that switched its source on started its loop:
    /// a source that plays on awake starts with no Play, so the Play hook never marked it, and the loop follow, which
    /// saw it still at its first sample and not marked, took it for one not playing and started it again (the Mossbone
    /// Mothers' fly loops at their Roar in Weave_03, twice in the friend's game). The replay then marks it Played.
    /// </summary>
    public static bool SwitchedOnStart(bool wasOn, bool isPlaying) => !wasOn && isPlaying && MarksSwitchedOnLoops();

    /// <summary>Not inlined: a twin skips it (a switched-on loop goes unmarked, and the follow starts it again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool MarksSwitchedOnLoops() => true;

    /// <summary>
    /// (coop, 0.7.1 sounds B, NOTES 3115) Whether the loop follow switches on a copy's source whose own object is off
    /// while the scene host's loop on it plays: a Dock Bomber at work as a player comes in (Dock_02, Dock_03). Its
    /// Behaviour's Dormant switches Clank Sound Loop off and Enter on; the copy's setup runs Dormant and never Enter, so
    /// the follow's Play landed on an off object and the other player never heard it clank. Only an object with nothing
    /// but its sound on it (audioOnly) and whose parent is on (the enemy itself out).
    /// </summary>
    public static bool WakesSource(bool playing, bool selfOn, bool parentOn, bool audioOnly) =>
        playing && !selfOn && parentOn && audioOnly && WakesOffSources();

    /// <summary>Not inlined: enemy_loops+bomber skips it (a switched-off source stays off, and silent).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WakesOffSources() => true;

    /// <summary>Not inlined: a twin skips it (a stale "not playing" stops a just-started loop again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WaitsForFirstReport() => true;
}
