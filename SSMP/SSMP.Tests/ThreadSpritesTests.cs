using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.6 world A) A Black Thread copy's cached sprites without the ones SSMP destroyed (NOTES 1275).</summary>
public class ThreadSpritesTests {
    [Fact]
    public void The_copys_destroyed_corpse_sprite_goes_and_the_rest_keep_their_order() {
        // Dock_04's Tar Slug copy: [its body, the original's copied corpse (destroyed), its own corpse]
        Assert.Equal([0, 2], ThreadSprites.Kept([true, false, true]));
        Assert.Equal(["body", "own corpse"], ThreadSprites.Pick(["body", "copied corpse", "own corpse"], [0, 2]));
    }

    [Fact]
    public void Every_destroyed_sprite_goes() {
        Assert.Equal([1], ThreadSprites.Kept([false, true, false]));
        Assert.Equal([], ThreadSprites.Kept([false, false]));
    }

    [Fact]
    public void An_original_with_none_destroyed_is_left_as_it_was() {
        Assert.Null(ThreadSprites.Kept([true, true]));
        Assert.Null(ThreadSprites.Kept([]));
    }
}
