using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class CopyClampsTests {
    [Fact]
    public void A_root_copys_local_clamp_is_freed() =>
        // the Song Reed's copy at the scene's root: its clamp would read its world x 86.10 against a local limit of 5
        Assert.True(CopyClamps.Frees(isRootCopy: true, localSpace: true));

    [Fact]
    public void A_world_clamp_stays() => Assert.False(CopyClamps.Frees(isRootCopy: true, localSpace: false));

    [Fact]
    public void A_childs_local_clamp_stays() =>
        // a copy's child is still under its own parent, so its local place is the original's
        Assert.False(CopyClamps.Frees(isRootCopy: false, localSpace: true));

    [Fact]
    public void A_clamped_copy_moved_after_its_placing_is_placed_again_for_physics() =>
        // the Last Judge at her edge: the clamp moved her copy 1.1 units after SSMP placed it
        Assert.True(CopyClamps.PlacesForPhysics(clamped: true, moved: true));

    [Fact]
    public void A_copy_with_no_clamp_keeps_its_late_mover() =>
        Assert.False(CopyClamps.PlacesForPhysics(clamped: false, moved: true));

    [Fact]
    public void A_clamped_copy_not_moved_is_left() => Assert.False(CopyClamps.PlacesForPhysics(clamped: true, moved: false));

    // the Phantom's plunge landing (2026-12-17_061752-sweep-pair4): her body sank under her clamp's 104.0 in the scene
    // host's game and its words alternated 102.68 (stepped) and 104.00 (drawn at the limit), then 104.18 as she stood up
    [Theory]
    [InlineData(false, 102.68f, true)]  // under the limit
    [InlineData(true, 104.00f, true)]   // drawn at the limit: her body may still be under it
    [InlineData(false, 104.00f, false)] // never under it
    [InlineData(true, 104.18f, false)]  // standing up: her copy is placed inside the clamp
    public void A_host_is_past_its_clamp_until_a_place_inside_it(bool before, float y, bool expected) =>
        Assert.Equal(expected, CopyClamps.HostPast(before, 76.70f, y, false, 0f, 0f, true, 104f, 200f));

    [Fact]
    public void A_copy_is_placed_inside_the_clamp_while_its_host_is() {
        Assert.Equal(104f, CopyClamps.Placed(102.91f, true, 104f, 200f, hostPast: false)); // the smoothing still below
        Assert.Equal(102.91f, CopyClamps.Placed(102.91f, true, 104f, 200f, hostPast: true));
        Assert.Equal(102.91f, CopyClamps.Placed(102.91f, false, 104f, 200f, hostPast: false));
        Assert.Equal(104.2f, CopyClamps.Placed(104.2f, true, 104f, 200f, hostPast: false));
    }

    [Fact]
    public void A_carried_censer_is_drawn_at_the_clamped_body_plus_the_hosts_offset() {
        // slam print r1 (2026-12-12_123616): the host's Censer Slam 31.65 past her body in each update, sent at 37.30
        // with her body at 5.65 and at 39.70 with it at 8.05; the friend's clamped body at 8.05 draws it at 39.70
        Assert.Equal((39.70f, 23.64f), Rounded(CopyClamps.CarriedAt(8.05f, 27.22f, 37.30f, 23.64f, 5.65f, 27.22f)));
        Assert.Equal((39.70f, 23.64f), Rounded(CopyClamps.CarriedAt(8.05f, 27.22f, 39.70f, 23.64f, 8.05f, 27.22f)));
    }

    [Fact]
    public void A_host_body_past_the_copys_clamp_is_outside_it() {
        // slam_wall lag 50 run 1 (2026-12-12_162806): the host's body at 6.94 and 6.14 against her xMin 8.54, the
        // friend's copy body smoothed inside at 8.74 (its clamp idle)
        Assert.True(CopyClamps.OutsideClamp(6.94f, 27.22f, true, 8.54f, 53.72f, false, 0f, 0f));
        Assert.True(CopyClamps.OutsideClamp(55.22f, 27.22f, true, 8.54f, 53.72f, false, 0f, 0f));
        Assert.True(CopyClamps.OutsideClamp(20f, 40f, false, 0f, 0f, true, 10f, 30f));
        Assert.False(CopyClamps.OutsideClamp(8.74f, 27.22f, true, 8.54f, 53.72f, false, 0f, 0f));
        Assert.False(CopyClamps.OutsideClamp(6.94f, 27.22f, false, 8.54f, 53.72f, false, 0f, 0f));
        Assert.False(CopyClamps.OutsideClamp(float.NaN, float.NaN, true, 8.54f, 53.72f, false, 0f, 0f));
    }

    [Fact]
    public void No_host_body_draws_nothing() {
        // the scene host's game had no enemy to send (NaN): its objects stay where SSMP placed them
        Assert.Null(CopyClamps.CarriedAt(8.05f, 27.22f, 37.30f, 23.64f, float.NaN, float.NaN));
    }

    private static (float, float) Rounded((float X, float Y)? at) {
        Assert.NotNull(at);
        return ((float) System.Math.Round(at!.Value.X, 2), (float) System.Math.Round(at.Value.Y, 2));
    }
}
