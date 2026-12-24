using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class LoopStartsTests {
    // (coop, 0.7.1 sounds B, NOTES 3115) the Dock Bombers' clank: the copy's Dormant switched its Clank Sound Loop off
    [Fact]
    public void A_switched_off_sound_object_is_switched_on_while_the_scene_hosts_loop_plays() {
        Assert.True(LoopStarts.WakesSource(playing: true, selfOn: false, parentOn: true, audioOnly: true));
        Assert.False(LoopStarts.WakesSource(playing: false, selfOn: false, parentOn: true, audioOnly: true));
        Assert.False(LoopStarts.WakesSource(playing: true, selfOn: true, parentOn: true, audioOnly: true));
        Assert.False(LoopStarts.WakesSource(playing: true, selfOn: false, parentOn: false, audioOnly: true));
        Assert.False(LoopStarts.WakesSource(playing: true, selfOn: false, parentOn: true, audioOnly: false));
    }

    // (coop, 0.7 sounds B, NOTES 2745) the Dock Flyer's clank starts as its source wakes, with no Play
    [Fact]
    public void A_loop_that_woke_playing_counts_as_playing_on_a_source_with_nothing_else() {
        Assert.True(LoopStarts.CopyLoops(isPlaying: true, moves: false, wasReportedPlaying: false, loopOnly: true));
        Assert.False(LoopStarts.CopyLoops(isPlaying: false, moves: false, wasReportedPlaying: false, loopOnly: true));
        Assert.False(LoopStarts.CopyLoops(isPlaying: true, moves: false, wasReportedPlaying: false));
    }

    // (coop, 0.7 sounds B, the project's ruling of 2026-12-12) a copy's replayed SetAudioClip after the loop
    // follow started that host start: Moorwing's idle loop, the replay 0.18 to 0.23 s after the follow under lag 50
    [Fact]
    public void A_replayed_clip_set_passes_by_a_loop_the_follow_just_started() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        starts.Followed(10f);
        Assert.False(LoopStarts.ReplayPlaysLoop(source, clipChanged: false, isPlaying: true, now: 10.228f));
    }

    [Fact]
    public void A_replayed_clip_set_plays_a_new_clip() {
        var source = new object();
        LoopStarts.Watch(source).Followed(10f);
        Assert.True(LoopStarts.ReplayPlaysLoop(source, clipChanged: true, isPlaying: true, now: 10.2f));
    }

    [Fact]
    public void A_replayed_clip_set_plays_a_stopped_loop() {
        var source = new object();
        LoopStarts.Watch(source).Followed(10f);
        Assert.True(LoopStarts.ReplayPlaysLoop(source, clipChanged: false, isPlaying: false, now: 10.2f));
    }

    [Fact]
    public void A_replayed_clip_set_long_after_the_follow_restarts_it() {
        var source = new object();
        LoopStarts.Watch(source).Followed(10f);
        Assert.True(LoopStarts.ReplayPlaysLoop(source, clipChanged: false, isPlaying: true,
            now: 10f + LoopStarts.OwnStartS + 0.01f));
    }

    [Fact]
    public void A_replayed_clip_set_restarts_a_loop_the_copy_itself_started() {
        var source = new object();
        LoopStarts.Watch(source);
        LoopStarts.Played(source, 10f);
        Assert.True(LoopStarts.ReplayPlaysLoop(source, clipChanged: false, isPlaying: true, now: 10.2f));
    }

    [Fact]
    public void Repeated_native_plays_advance_the_shared_observation() {
        var source = new object();
        var first = LoopStarts.Watch(source);
        Assert.Equal(0u, first.Number);
        LoopStarts.Played(source, 0f);
        Assert.Same(first, LoopStarts.Watch(source));
        LoopStarts.Played(source, 0f);
        Assert.Equal(2u, first.Number);
    }

    [Fact]
    public void Unobserved_audio_does_not_create_a_past_restart() {
        var source = new object();
        LoopStarts.Played(source, 0f);
        Assert.Equal(0u, LoopStarts.Watch(source).Number);
    }

    [Fact]
    public void Each_source_has_its_own_starts() {
        var a = new object();
        var b = new object();
        var first = LoopStarts.Watch(a);
        var second = LoopStarts.Watch(b);
        LoopStarts.Played(a, 0f);
        Assert.Equal(1u, first.Number);
        Assert.Equal(0u, second.Number);
    }

    [Fact]
    public void A_sent_action_does_not_also_request_a_component_restart() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        LoopStarts.Played(source, 0f);
        LoopStarts.SentAction(source);
        Assert.Equal(0u, starts.Number);
        Assert.False(LoopStarts.NeedsPlay(true, true, 0u, starts.Number, true));
    }

    [Fact]
    public void Component_plays_survive_on_a_source_also_started_by_actions() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        LoopStarts.Played(source, 0f);
        LoopStarts.Played(source, 0f);
        LoopStarts.SentAction(source);
        Assert.Equal(1u, starts.Number);
        LoopStarts.Played(source, 0f);
        Assert.Equal(2u, starts.Number);
        Assert.True(LoopStarts.NeedsPlay(true, true, 1u, starts.Number, true));
    }

    [Fact]
    public void An_actions_play_this_frame_is_not_also_a_restart() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        LoopStarts.Played(source, 5f);
        Assert.True(LoopStarts.SentPlay(source, 5f));
        Assert.Equal(0u, starts.Number);
    }

    [Fact]
    public void An_action_on_a_loop_already_playing_keeps_its_earlier_start() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        LoopStarts.Played(source, 5f);
        Assert.False(LoopStarts.SentPlay(source, 6f));
        Assert.Equal(1u, starts.Number);
    }

    [Fact]
    public void A_loop_an_action_just_started_waits_for_the_hosts_first_report() {
        // the Conchflies' Loop Drill In and Sister Splinter's Audio Loop Flailing (probe 2026-12-06_152959-sweep-pair2):
        // the copy's replayed action plays the loop, the next update still says "not playing" (the host reports a loop
        // once its clip moves, a frame or two after its Play), and the follow stopped it, then played it again
        Assert.False(LoopStarts.StopsLoop(playing: false, isPlaying: true, wasReportedPlaying: false, justStarted: true));
    }

    [Fact]
    public void A_loop_a_copied_switch_on_started_is_the_copys_own_start() {
        // (sounds A, SSMP e7e4049) a source that plays on awake starts its loop with no Play when the copied
        // SetAudioSource switches it on: the Mossbone Mothers' fly loops at their Roar in Weave_03
        Assert.True(LoopStarts.SwitchedOnStart(wasOn: false, isPlaying: true));
        Assert.False(LoopStarts.SwitchedOnStart(wasOn: true, isPlaying: true));
        Assert.False(LoopStarts.SwitchedOnStart(wasOn: false, isPlaying: false));
    }

    [Fact]
    public void A_loop_the_host_stopped_stops_at_once() {
        Assert.True(LoopStarts.StopsLoop(playing: false, isPlaying: true, wasReportedPlaying: true, justStarted: true));
        Assert.True(LoopStarts.StopsLoop(playing: false, isPlaying: true, wasReportedPlaying: false, justStarted: false));
        Assert.False(LoopStarts.StopsLoop(playing: true, isPlaying: true, wasReportedPlaying: false, justStarted: true));
        Assert.False(LoopStarts.StopsLoop(playing: false, isPlaying: false, wasReportedPlaying: true, justStarted: false));
    }

    [Fact]
    public void A_loop_the_follow_just_started_is_still_starting() {
        var source = new object();
        LoopStarts.Watch(source);
        LoopStarts.Played(source, 5f);
        Assert.True(LoopStarts.StartedNow(source, 5.1f));
        Assert.False(LoopStarts.StartedNow(source, 5f + LoopStarts.StartS));
        Assert.False(LoopStarts.StartedNow(new object(), 5.1f));
    }

    [Fact]
    public void Reporting_one_sent_action_twice_cannot_consume_an_earlier_play() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        LoopStarts.Played(source, 0f);
        LoopStarts.Played(source, 0f);
        LoopStarts.SentAction(source);
        LoopStarts.SentAction(source);
        Assert.Equal(1u, starts.Number);
    }

    [Fact]
    public void Unobserved_or_silent_action_reports_do_not_change_other_sources() {
        var observed = new object();
        var unseen = new object();
        var starts = LoopStarts.Watch(observed);
        LoopStarts.Played(observed, 0f);
        LoopStarts.Played(unseen, 0f);
        LoopStarts.SentAction(unseen);
        Assert.Equal(1u, starts.Number);
        var later = LoopStarts.Watch(unseen);
        LoopStarts.SentAction(unseen);
        Assert.Equal(0u, later.Number);
    }

    [Theory]
    [InlineData(true, 0u, 1u, false)]
    [InlineData(true, 7u, 8u, false)]
    [InlineData(false, 0u, 1u, true)]
    public void First_playing_packet_keeps_an_action_started_loop(bool copyPlaying,
        uint previous, uint current, bool play) {
        Assert.Equal(play, LoopStarts.NeedsPlay(true, copyPlaying, previous, current, false));
    }

    [Theory]
    [InlineData(false, false, 1u, 2u, false)]
    [InlineData(false, true, 1u, 2u, false)]
    [InlineData(true, false, 0u, 0u, true)]
    [InlineData(true, true, 0u, 0u, false)]
    [InlineData(true, true, 3u, 3u, false)]
    [InlineData(true, true, 3u, 4u, true)]
    [InlineData(true, true, uint.MaxValue, 0u, true)]
    public void Only_a_new_play_restarts_an_already_playing_copy(bool playing, bool wasPlaying,
        uint previous, uint current, bool play) {
        Assert.Equal(play, LoopStarts.NeedsPlay(playing, wasPlaying, previous, current, true));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_loop_the_copy_just_started_is_not_restarted_by_the_hosts_count(bool justStarted, bool play) {
        // Coral_11's Drill In: the copy's replayed action started it, the host's count came 42 ms later
        Assert.Equal(play, LoopStarts.NeedsPlay(true, true, 3u, 4u, true, justStarted));
        Assert.True(LoopStarts.NeedsPlay(true, false, 3u, 3u, true, justStarted)); // a stopped copy still plays
    }

    [Fact]
    public void The_follows_own_start_is_not_the_copys() {
        // Bone_East_02's Fields Goomba: the host's run loop again 0.19 s after the follow started the copy's
        var source = new object();
        var starts = LoopStarts.Watch(source);
        Assert.False(starts.OwnStart(1f));
        LoopStarts.Played(source, 5f);
        Assert.True(starts.OwnStart(5.19f));
        starts.Followed(5f);
        Assert.False(starts.OwnStart(5.19f));
        LoopStarts.Played(source, 6f); // and then the copy's own action
        Assert.True(starts.OwnStart(6.04f));
        Assert.False(starts.OwnStart(6f + LoopStarts.OwnStartS));
    }

    [Fact]
    public void A_one_shot_on_a_stopped_copy_loop_lets_the_host_start_it() {
        // Bone_18's Pilgrim 05: his land one-shot still sounded on the walk loop's source as the host's walk came
        var looping = LoopStarts.CopyLoops(isPlaying: true, moves: false, wasReportedPlaying: false);
        Assert.False(looping);
        Assert.True(LoopStarts.NeedsPlay(true, looping, 3, 4, false));
    }

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(false, true, true, false)]
    public void A_moving_or_reported_copy_loop_counts_as_playing(bool isPlaying, bool moves, bool reported,
        bool looping) {
        Assert.Equal(looping, LoopStarts.CopyLoops(isPlaying, moves, reported));
    }

    [Theory]
    [InlineData(10f, 10f, true)]
    [InlineData(10f, 10.017f, true)]
    [InlineData(10f, 10.3f, false)]
    [InlineData(float.NegativeInfinity, 0f, false)]
    public void A_copy_loop_counts_as_moving_only_while_it_starts(float playedAt, float now, bool started) {
        // a copied FSM played the beastflies' charge loop; the scene host's start of it came a frame later
        Assert.Equal(started, LoopStarts.JustStarted(playedAt, now));
    }

    [Fact]
    public void A_loop_play_keeps_its_time_until_the_follow_stops_the_source() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        Assert.Equal(float.NegativeInfinity, starts.PlayedAt);
        LoopStarts.Played(source, 5f);
        Assert.Equal(5f, starts.PlayedAt);
        starts.Stopped();
        Assert.Equal(float.NegativeInfinity, starts.PlayedAt);
    }

    [Theory]
    [InlineData(false, false, "run_1", "run_2", true)]
    [InlineData(false, true, "run_1", "run_2", false)] // it sounds: a new clip would cut it
    [InlineData(true, false, "run_1", "run_2", false)] // the playing loop's clip is taken with its start
    [InlineData(false, false, "run_2", "run_2", false)]
    [InlineData(false, false, "", "run_2", false)] // the host's source holds none
    public void A_silent_copy_takes_the_clip_the_host_set(bool playing, bool sounds, string clip, string own, bool takes) =>
        Assert.Equal(takes, LoopStarts.TakesSilentClip(playing, sounds, clip, own));

    [Fact]
    public void A_copy_source_the_clone_lacks_has_no_starts() {
        // Dock_09's Dock Guard Slasher (the 0.3.21 gate, 2026-11-11_123256): its clone has no Projectile sound, which
        // DamagePairs.Paired leaves null; watching it threw ArgumentNullException and the room's entities were not made
        var a = new object();
        var b = new object();
        var starts = LoopStarts.WatchCopies(new[] { a, null, b });
        Assert.Equal(3, starts.Length);
        Assert.Same(LoopStarts.Watch(a), starts[0]);
        Assert.Null(starts[1]);
        Assert.Same(LoopStarts.Watch(b), starts[2]);
    }

    // (0.7 sounds B, NOTES 2749) the scene host's loop start and its stop one frame later reached the friend's game in one
    // frame: the follow's own Play of that frame ended the stop's watch, and the Pilgrim's walk loop ran on 1 to 3 s
    [Fact]
    public void The_follows_own_play_just_before_the_watch_does_not_end_it() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        LoopStarts.Played(source, 5f);
        Assert.False(starts.PlayedSince(starts.Number, 5f));
    }

    [Fact]
    public void A_play_after_the_watch_began_ends_it_in_the_same_frame_too() {
        var source = new object();
        var starts = LoopStarts.Watch(source);
        LoopStarts.Played(source, 5f);
        var number = starts.Number;
        LoopStarts.Played(source, 5f);
        Assert.True(starts.PlayedSince(number, 5f));
    }
}
