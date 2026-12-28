using SSMP.Animation;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.3) Which clips the server keeps for a player who enters the room.</summary>
public class AnimationClipsTests {
    [Theory]
    [InlineData(AnimationClip.Idle, true)]
    [InlineData(AnimationClip.WoundZap, true)]
    [InlineData(AnimationClip.IntoSteer, true)]
    [InlineData(AnimationClip.KneelFront, true)]
    [InlineData(AnimationClip.BindBurstGroundAlt, true)]
    [InlineData(AnimationClip.DashEnd, false)]
    [InlineData(AnimationClip.ToolLongpin, false)]
    [InlineData(AnimationClip.Footstep, false)]
    [InlineData(AnimationClip.HitBurst, false)]
    internal void A_pose_is_kept_an_effect_is_not(AnimationClip clip, bool pose) =>
        Assert.Equal(pose, AnimationClips.IsPose((ushort) clip));
}
