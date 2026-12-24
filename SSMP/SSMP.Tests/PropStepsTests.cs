using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds A (NOTES 1871): Greymoor_05's pole hit sound missing 1 of 2 in the friend's game: the scene host's two hits
// on one pole's links, taken there in two physics steps, were given at once in the friend's game, where the game's
// HitRigidbody2D ignored the second (its group was hit in that step)
public class PropStepsTests {
    [Fact]
    public void A_second_hit_in_one_step_waits_for_the_next_step() {
        var queue = new StepQueue<string>();
        Assert.True(queue.Offer("Chain Link 1", 1.0, 10.0));
        Assert.False(queue.Offer("Chain Link 2", 1.0, 10.0));
        Assert.Equal(1, queue.Count);
        queue.Tick(10.1);
        Assert.False(queue.Next(1.0, 10.1, out _)); // the same step: still waits
        queue.Tick(10.2);
        Assert.True(queue.Next(1.1, 10.2, out var next));
        Assert.Equal("Chain Link 2", next);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Hits_keep_their_order_and_a_new_one_waits_behind_those_waiting() {
        var queue = new StepQueue<int>();
        Assert.True(queue.Offer(1, 1.0, 10.0));
        Assert.False(queue.Offer(2, 1.0, 10.0));
        queue.Tick(10.1);
        Assert.False(queue.Offer(3, 1.1, 10.1)); // a later step, but 2 waits: it goes first
        queue.Tick(10.2);
        Assert.True(queue.Next(1.1, 10.2, out var a));
        Assert.Equal(2, a);
        queue.Tick(10.3);
        Assert.False(queue.Next(1.1, 10.3, out _));
        queue.Tick(10.4);
        Assert.True(queue.Next(1.2, 10.4, out var b));
        Assert.Equal(3, b);
        queue.Tick(10.5);
        Assert.True(queue.Offer(4, 1.3, 10.6)); // none waits, a later step: at once
    }

    // the together strike's fix runs of 2026-12-10 1:48 AM to 2:03 AM: the friend's game held 0.5 s took both hits in one
    // frame and gave the second the next frame, its unscaled time 0.56 s on; the game's same-clip limit counts down in a
    // frame's Update, so that frame had not counted it yet: two hits that drew the same clip played it once
    [Fact]
    public void After_a_held_frame_the_gap_counts_from_the_frame_after_the_given_hit() {
        var queue = new StepQueue<string>();
        Assert.True(queue.Offer("Chain Link 1", 1.0, 10.0));
        queue.Tick(10.56);
        Assert.False(queue.Offer("Chain Link 2", 1.2, 10.56));
        queue.Tick(10.58);
        Assert.False(queue.Next(1.22, 10.58, out _));
        queue.Tick(10.63);
        Assert.True(queue.Next(1.24, 10.63, out var next));
        Assert.Equal("Chain Link 2", next);
    }

    [Fact]
    public void A_full_queue_drops_the_new_hit() {
        var queue = new StepQueue<int>();
        Assert.True(queue.Offer(0, 1.0, 10.0));
        for (var i = 1; i <= PropSteps.Most + 1; i++) Assert.False(queue.Offer(i, 1.0, 10.0));
        Assert.Equal(PropSteps.Most, queue.Count);
    }

    // the proof's fix runs (2026-12-09 16:49, 16:53): spaced one physics step, the friend's game still played 1 of the
    // host's 2 when both drew the same clip: the game plays a clip again only after its same-clip limit
    // (AudioEventManager, Audio.AudioEventFrequencyLimit; under 0.052 s: run 132635's host played breakable_pole_hit_1
    // twice that far apart)
    [Fact]
    public void A_waiting_hit_also_waits_out_the_same_clip_limit() {
        var queue = new StepQueue<string>();
        Assert.True(queue.Offer("Chain Link 1", 1.0, 10.0));
        Assert.False(queue.Offer("Chain Link 2", 1.0, 10.0));
        queue.Tick(10.017);
        Assert.False(queue.Next(1.02, 10.017, out _)); // the next step, one frame later: within the limit
        queue.Tick(10.05);
        Assert.False(queue.Next(1.04, 10.05, out _));
        queue.Tick(10.067);
        Assert.False(queue.Next(1.06, 10.067, out _));
        queue.Tick(10.083);
        Assert.True(queue.Next(1.08, 10.083, out var next));
        Assert.Equal("Chain Link 2", next);
        queue.Tick(10.1);
        Assert.False(queue.Offer("Chain Link End", 1.1, 10.1)); // none waits, but within the gap: it waits
    }
}
