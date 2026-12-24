using System.Collections.Generic;
using BossRule;
using Xunit;

public class DeadLoadsTests {
    [Fact]
    public void Destroyed_loaders_go_and_a_live_one_still_waiting_stays() {
        var listed = new List<string> { "gone 1", "waiting", "gone 2" };
        var released = new List<string>();
        DeadLoads.Drop(listed, x => x.StartsWith("gone"), released.Add);
        Assert.Equal(["waiting"], listed);
        Assert.Equal(["gone 2", "gone 1"], released);
    }

    [Fact]
    public void Each_is_released_once() {
        var listed = new List<string> { "gone" };
        var released = 0;
        DeadLoads.Drop(listed, _ => true, _ => released++);
        DeadLoads.Drop(listed, _ => true, _ => released++);
        Assert.Equal(1, released);
    }
}
