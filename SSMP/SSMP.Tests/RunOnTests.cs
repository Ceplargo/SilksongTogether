using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class RunOnTests {
    [Fact]
    public void A_normal_frame_moves_on() {
        // a frame at 60 a second: its physics step moves the copy on to 0.037 s after the last placement
        Assert.False(RunOn.Stops(0.017f, 0f, 0.02f, false));
    }

    [Fact]
    public void A_frame_at_20_a_second_still_moves_on() {
        Assert.False(RunOn.Stops(0.025f, 0f, 0.02f, false));
    }

    [Fact]
    public void A_long_frame_stops_the_copy() {
        // the combined 0.3.15 gate: a 266 ms frame in the friend's game carried its copy of the Phantom's pin 16.8 units
        // on at the host's speed, 8.7 ahead of the host's slowing pin
        Assert.True(RunOn.Stops(0.266f, 0f, 0.02f, false));
    }

    [Fact]
    public void A_step_that_would_carry_it_past_the_limit_stops_it() {
        // 0.5 enemies A: runon under lag, steps starting 0.003, 0.023 and 0.043 s after the placement all ran, 0.06 s at
        // the host's last speed while the host's pin slowed to a stop (traced: 1.04 units)
        Assert.True(RunOn.Stops(0.043f, 0.003f, 0.02f, false));
    }

    [Fact]
    public void A_step_into_the_ground_stops_it() {
        // 0.5 enemies A: runon under lag, a step 0.017 s after the placement carried the friend's copy of the pin 0.92
        // units into the wall the host's stuck in (traced, run 173145)
        Assert.True(RunOn.Stops(0.017f, 0f, 0.02f, true));
    }

    [Theory]
    [InlineData(46f, 0f, 0.9f, 0.2f, 0.9f, 0f)]  // the pin flying right: its right edge, level with its centre
    [InlineData(-46f, 0f, 0.9f, 0.2f, -0.9f, 0f)]  // flying left: its left edge
    [InlineData(-26f, -37f, 0.9f, 0.2f, -0.9f, -0.2f)]  // down and left: that corner
    [InlineData(0f, 0f, 0.9f, 0.2f, 0f, 0f)]  // at rest: its centre
    public void The_leading_edge_is_on_the_side_it_moves_to(float vx, float vy, float ex, float ey, float x, float y) {
        Assert.Equal((x, y), RunOn.Lead(vx, vy, ex, ey));
    }

    [Fact]
    public void A_copy_placed_in_the_latest_placement_is_kept() {
        Assert.False(RunOn.Forgets(1.0f, 1.0f));
    }

    [Fact]
    public void A_copy_no_longer_placed_is_forgotten() {
        // round five's review: a copy the scene host's update left out (ended in its game) or that no update reached
        // within MaxPrediction gets no more placements, and stopped it could hang short of the wall its host's copy hit
        // (found in the code); it goes on by itself, as before the stop
        Assert.True(RunOn.Forgets(1.0f, 1.3f));
    }
}
