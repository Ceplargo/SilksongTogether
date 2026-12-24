using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (coop, 0.7 hits, NOTES 2680 and 2681) the copies' extra singing and cut voices
public class LoopMovesTests {
    private const float Never = float.NegativeInfinity;

    [Fact]
    public void A_voice_on_a_source_left_at_a_random_position_is_no_loop() {
        // Bone Circler, Coral Conch Shooter: RandomAudioStartPosition set 70467 on a source that never plays its loop
        var loop = new LoopMoves();
        Assert.False(loop.Plays(false, 0, Never, 1f));
        Assert.False(loop.Plays(false, 70467, Never, 1.02f));
        for (var t = 1.04f; t < 2f; t += 0.02f) Assert.False(loop.Plays(true, 70467, Never, t));
    }

    [Fact]
    public void A_voice_played_as_the_position_goes_back_to_0_is_no_loop() {
        // the Bone Circler Vicious: its voice action stops the source first
        var loop = new LoopMoves();
        Assert.False(loop.Plays(false, 70467, Never, 1f));
        Assert.False(loop.Plays(true, 0, Never, 1.02f));
        Assert.False(loop.Plays(true, 0, Never, 1.04f));
    }

    [Fact]
    public void A_loop_from_its_start_counts_the_frame_it_moves() {
        var loop = new LoopMoves();
        Assert.False(loop.Plays(false, 0, Never, 1f));
        Assert.False(loop.Plays(true, 0, 1.02f, 1.02f));
        Assert.True(loop.Plays(true, 1024, 1.02f, 1.04f));
        Assert.True(loop.Plays(true, 2048, 1.02f, 1.06f));
    }

    [Fact]
    public void A_loop_played_from_a_random_position_counts_at_once() {
        var loop = new LoopMoves();
        Assert.False(loop.Plays(false, 70467, Never, 1f));
        Assert.True(loop.Plays(true, 70467, 1.02f, 1.02f));
        Assert.True(loop.Plays(true, 71491, 1.02f, 1.04f));
    }

    [Fact]
    public void A_loop_that_starts_while_a_voice_sounds_counts_as_it_moves() {
        var loop = new LoopMoves();
        Assert.False(loop.Plays(true, 0, Never, 1f));
        Assert.False(loop.Plays(true, 0, Never, 1.5f));
        Assert.True(loop.Plays(true, 1024, Never, 1.52f)); // no Play seen: an awake loop, or a delayed one
    }

    [Fact]
    public void A_playing_loop_goes_on_over_a_held_position_and_its_wrap() {
        // two frames in one audio step, a pitch of 0, a hitch; then round to 0
        var loop = new LoopMoves();
        loop.Plays(false, 0, Never, 1f);
        loop.Plays(true, 1024, Never, 1.02f);
        loop.Plays(true, 2048, Never, 1.04f);
        Assert.True(loop.Plays(true, 2048, Never, 1.06f));
        Assert.True(loop.Plays(true, 2048, Never, 9f));
        Assert.True(loop.Plays(true, 0, Never, 9.02f));
    }

    [Fact]
    public void A_loop_played_again_before_its_second_move_goes_on() {
        // Bone_East_02's Fields Goomba: its run loop from a random position, and its Turn plays it again 39 ms later
        var loop = new LoopMoves();
        Assert.False(loop.Plays(false, 45158, Never, 1f));
        Assert.True(loop.Plays(true, 45158, 1.01f, 1.01f));
        Assert.True(loop.Plays(true, 46182, 1.01f, 1.03f));
        Assert.True(loop.Plays(true, 0, 1.05f, 1.05f));
        Assert.True(loop.Plays(true, 0, 1.05f, 1.06f));
        Assert.True(loop.Plays(true, 1024, 1.05f, 1.08f));
    }

    [Fact]
    public void A_loop_stopped_for_a_voice_before_its_second_move_is_no_loop() {
        // the same, but its position goes back to 0 with no new Play: a Stop, and a one-shot on the source
        var loop = new LoopMoves();
        loop.Plays(false, 45158, Never, 1f);
        loop.Plays(true, 45158, 1.01f, 1.01f);
        Assert.True(loop.Plays(true, 46182, 1.01f, 1.03f));
        Assert.False(loop.Plays(true, 0, 1.01f, 1.05f));
    }

    [Fact]
    public void A_loop_stopped_for_a_voice_in_one_frame_ends_while_the_voice_sounds() {
        // (0.7 sounds B) the Pilgrims' attack stops their voice loop and cries on its source in the same frame: it counted
        // as playing for the whole cry, and a copy whose cry ended first started the loop
        var loop = new LoopMoves();
        loop.Plays(false, 0, Never, 1f);
        loop.Plays(true, 1024, Never, 1.02f);
        Assert.True(loop.Plays(true, 2048, Never, 1.04f));
        Assert.True(loop.Plays(true, 0, Never, 1.06f)); // it may have wrapped round
        Assert.False(loop.Plays(true, 0, Never, 1.07f + LoopStarts.StartS));
        Assert.False(loop.Plays(true, 0, Never, 2.4f));
        Assert.True(loop.Plays(true, 0, 2.5f, 2.5f) || loop.Plays(true, 1024, 2.5f, 2.52f)); // played again: it counts as it moves
        Assert.True(loop.Plays(true, 2048, 2.5f, 2.54f));
    }

    [Fact]
    public void A_loop_that_stops_stops_at_once() {
        var loop = new LoopMoves();
        loop.Plays(false, 0, Never, 1f);
        loop.Plays(true, 1024, Never, 1.02f);
        loop.Plays(true, 2048, Never, 1.04f);
        Assert.False(loop.Plays(false, 0, Never, 1.06f));
    }

    [Fact]
    public void A_voice_on_a_paused_loops_source_is_no_loop_and_the_unpaused_loop_is() {
        // a source out of the camera's view (AudioSourceVisibilityPause) keeps its position
        var loop = new LoopMoves();
        loop.Plays(false, 0, Never, 1f);
        loop.Plays(true, 1024, Never, 1.02f);
        loop.Plays(true, 2048, Never, 1.04f);
        Assert.False(loop.Plays(false, 2048, Never, 1.06f));
        Assert.False(loop.Plays(true, 2048, Never, 3f));
        Assert.True(loop.Plays(true, 3072, Never, 3.02f));
    }

    [Fact]
    public void A_position_set_while_a_voice_sounds_counts_only_briefly() {
        // one jump, then still: RandomAudioStartPosition's Start in the frame the enemy calls out
        var loop = new LoopMoves();
        Assert.False(loop.Plays(false, 0, Never, 1f));
        loop.Plays(true, 70467, Never, 1.02f);
        Assert.False(loop.Plays(true, 70467, Never, 1.02f + LoopStarts.StartS + 0.01f));
    }

    [Fact]
    public void A_loop_already_playing_at_the_first_read_counts_at_once_and_goes_on() {
        // this game takes the room over, or the enemy wakes with its loop on: no stop and start in the friend's game
        var loop = new LoopMoves();
        Assert.True(loop.Plays(true, 50000, Never, 1f));
        Assert.True(loop.Plays(true, 51024, Never, 1.02f));
        loop.Reset();
        Assert.True(loop.Plays(true, 90000, Never, 8f));
        Assert.True(loop.Plays(true, 91024, Never, 8.02f));
        Assert.True(loop.Plays(true, 92048, Never, 8.04f));
        Assert.True(loop.Plays(true, 92048, Never, 9f));
    }

    [Theory]
    [InlineData(5460, true, true)] // a loop the follow started, moving
    // a copied stop already ended the loop: the Phantom's landing, 37 ms in; the Slasher's roar (Dock_09, lag 50), 66 ms
    // in, its preach loop started under StartS before; or one started a moment ago, which moves in a frame or two
    [InlineData(0, true, false)]
    [InlineData(0, false, false)] // the Dock Workers' attack voice
    [InlineData(70467, false, false)] // a copy's first voice, on its own random position
    public void A_stop_stops_a_copy_at_once_only_when_its_loop_is_sure_to_play(int position, bool wasReported,
        bool sure) {
        Assert.Equal(sure, LoopMoves.SureLoop(position, wasReported));
    }

    [Theory]
    [InlineData(10f, Never, 10.05f, true)]
    [InlineData(10f, Never, 10.11f, false)]
    [InlineData(10f, 9.95f, 10.15f, true)] // a loop just started may take StartS to move
    [InlineData(10f, 9.95f, 10.21f, false)]
    public void A_copys_source_is_watched_while_its_loop_may_still_start(float since, float playedAt, float now,
        bool watches) {
        Assert.Equal(watches, LoopMoves.Watches(since, playedAt, now));
    }

    [Theory]
    [InlineData(true, false, false, true)] // a voice sounds on the copy as the host's loop starts
    [InlineData(true, true, false, false)] // the host's loop stopped for a voice in one frame, not reported yet
    [InlineData(true, false, true, false)] // the copy's own action just started it
    [InlineData(false, false, false, false)]
    public void A_start_is_watched_only_when_the_copys_loop_may_be_a_voice(bool looping, bool wasReported,
        bool justStarted, bool watched) {
        Assert.Equal(watched, LoopMoves.UnsureStart(looping, wasReported, justStarted));
    }

    [Theory]
    [InlineData(0, 1024, true)]
    [InlineData(70467, 71491, true)]
    [InlineData(70467, 900, true)] // round its end
    [InlineData(70467, 70467, false)]
    [InlineData(0, 0, false)]
    [InlineData(70467, 0, false)] // stopped
    public void A_watched_copys_loop_shows_by_its_position(int from, int position, bool moved) {
        Assert.Equal(moved, LoopMoves.Moved(from, position));
    }

    // (0.7 sounds B, NOTES 2749) the scene host's next sound sent "not playing" again while the stop was watched for
    [Theory]
    [InlineData(false, false, true, true)]  // still stopped: the stop's watch goes on
    [InlineData(true, true, false, true)]  // still playing: the start's goes on
    [InlineData(true, false, true, false)]  // it plays again: the stop's ends
    [InlineData(false, true, false, false)]  // it stopped: the start's ends
    [InlineData(false, false, false, false)]
    public void A_report_that_says_the_same_leaves_the_watch_running(bool playing, bool forStart, bool forStop, bool keeps) =>
        Assert.Equal(keeps, LoopMoves.KeepsWatch(playing, forStart, forStop));
}
