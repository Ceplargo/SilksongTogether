using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class HitKindTests {
    [Fact]
    public void A_hits_kind_comes_back_as_sent() {
        var kind = HitKind.Pack(5, 2, 3);
        Assert.True(HitKind.IsHit(kind));
        Assert.Equal((5, 2, 3), HitKind.Unpack(kind));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(7)]
    public void A_tools_flags_go_along_and_leave_the_rest_of_the_kind(int tool) {
        var kind = HitKind.Pack(5, 2, 3, tool);
        Assert.Equal(tool, HitKind.Tool(kind));
        Assert.Equal((5, 2, 3), HitKind.Unpack(kind));
        Assert.True(HitKind.IsHit(kind));
        Assert.False(HitKind.IsTick(kind));
        Assert.Equal(tool, HitKind.Tool(HitKind.ForDrop(kind, notedFrame: 100, frame: 101)));
    }

    [Fact]
    public void A_nail_a_tick_and_a_bare_drop_carry_no_tool() {
        Assert.Equal(0, HitKind.Tool(HitKind.Pack(255, 255, 255)));
        Assert.Equal(0, HitKind.Tool(HitKind.Tick));
        Assert.Equal(0, HitKind.Tool(HitKind.None));
    }

    [Fact]
    public void A_nail_hit_with_no_element_is_still_a_hit() => Assert.True(HitKind.IsHit(HitKind.Pack(0, 0, 0)));

    [Fact]
    public void A_drop_with_no_hit_is_none() => Assert.False(HitKind.IsHit(HitKind.None));

    [Fact]
    public void A_kind_noted_in_its_drops_frame_or_the_next_goes_with_it() {
        Assert.Equal(7, HitKind.ForDrop(7, notedFrame: 100, frame: 101));
        Assert.Equal(HitKind.None, HitKind.ForDrop(7, notedFrame: 100, frame: 103));
    }

    [Fact]
    public void A_ticks_drop_is_a_tick_and_no_hit() {
        var kind = HitKind.TickOver(HitKind.None, notedFrame: -10, frame: 100);
        Assert.True(HitKind.IsTick(kind));
        Assert.False(HitKind.IsHit(kind));
    }

    [Fact]
    public void A_hit_noted_in_the_ticks_frame_keeps_its_kind() {
        var hit = HitKind.Pack(4, 0, 1);
        Assert.Equal(hit, HitKind.TickOver(hit, notedFrame: 100, frame: 100));
        Assert.False(HitKind.IsTick(hit));
    }

    [Fact]
    public void A_stale_hit_note_gives_way_to_the_tick() =>
        Assert.True(HitKind.IsTick(HitKind.TickOver(HitKind.Pack(4, 0, 1), notedFrame: 90, frame: 100)));

    [Fact]
    public void A_missed_hit_keeps_its_kind() {
        var hits = new MissedHits();
        hits.Landed(10.0, 0.5f, HitKind.Pack(4, 0, 1), before: 455);
        var due = hits.DueHits(10.1, atOnce: true);
        Assert.Single(due);
        Assert.Equal((0.5f, HitKind.Pack(4, 0, 1), 455), due[0]);
    }
}
