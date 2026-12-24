using System;
using System.Collections.Generic;
using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class CatchUpTests {
    // (0.6) Dock_04: the threaded Tar Slug's copy threw in the friend's catch-up, and the core after it never got its
    // data; every entity after a fault is still applied
    [Fact]
    public void One_entitys_fault_leaves_the_rest_applied() {
        var applied = new List<int>();
        var faults = new List<int>();
        CatchUp.Each(new[] { 1, 2, 3 }, i => {
            if (i == 2) throw new InvalidOperationException("Tar Slug");
            applied.Add(i);
        }, (i, _) => faults.Add(i));
        Assert.Equal(new[] { 1, 3 }, applied);
        Assert.Equal(new[] { 2 }, faults);
    }

    [Fact]
    public void With_no_fault_each_is_applied_in_order() {
        var applied = new List<int>();
        CatchUp.Each(new[] { 1, 2, 3 }, applied.Add, (_, e) => throw e);
        Assert.Equal(new[] { 1, 2, 3 }, applied);
    }
}
