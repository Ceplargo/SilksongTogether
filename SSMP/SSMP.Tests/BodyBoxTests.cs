using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class BodyBoxTests {
    [Fact]
    public void The_first_box_is_sent() => Assert.True(BodyBox.Changed(null, [1f, 4.2f, 1.5f, -1.8f, -2.2f]));

    [Fact]
    public void A_new_frames_size_is_sent() =>
        Assert.True(BodyBox.Changed([1f, 4.19f, 1.5f, -1.81f, -2.18f], [1f, 3.84f, 3.14f, -1.81f, -2.18f]));

    [Fact]
    public void Switched_off_is_sent() =>
        Assert.True(BodyBox.Changed([1f, 9.7f, 3.3f, 0f, 0f], [0f, 9.7f, 3.3f, 0f, 0f]));

    [Fact]
    public void A_turn_is_sent() =>
        // her copy kept a replayed turn (335.8 degrees) for seconds under lag while the host's was at 0 (NOTES 339)
        Assert.True(BodyBox.Changed([1f, 9.7f, 3.3f, 0f, 0f, 0f], [1f, 9.7f, 3.3f, 0f, 0f, 335.8f]));

    [Fact]
    public void The_same_box_is_not_sent() =>
        Assert.False(BodyBox.Changed([1f, 9.7f, 3.3f, 0f, 0f], [1f, 9.705f, 3.3f, 0f, 0f]));

    [Fact]
    public void The_first_numbered_box_is_applied() => Assert.True(BodyBox.Newer(-1, 0));

    [Fact]
    public void The_next_box_is_applied() => Assert.True(BodyBox.Newer(4, 5));

    [Fact]
    public void An_older_box_sent_again_after_a_newer_one_is_dropped() =>
        // the copy's box back on 0.13 s after it went off, sized as an earlier frame (run 2026-11-19_074229-sweep-pair5)
        Assert.False(BodyBox.Newer(5, 4));

    [Fact]
    public void The_same_box_twice_is_dropped() => Assert.False(BodyBox.Newer(5, 5));

    [Fact]
    public void Laces_tower_body_follows_its_box() =>
        // her CrossSlash turns her root box off; the copy's stayed on about 1 s (run 2026-12-02_090030-pair3, NOTES 972)
        Assert.True(BodyBox.Added("Lace Boss2 New"));

    [Fact]
    public void Only_her_tower_body() {
        Assert.False(BodyBox.Added("Lace Boss1"));
        Assert.False(BodyBox.Added("Lost Lace Boss"));
        Assert.False(BodyBox.Added("Bone Beast"));
    }

    [Fact]
    public void Numbers_wrap() {
        Assert.True(BodyBox.Newer(65530, 2));
        Assert.False(BodyBox.Newer(2, 65530));
    }
}
