using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class HitFeedbackTests {
    // the Phantom's Stab End (Sounds A's 2026-12-06_144106-sweep, frame 49605): its flash and the DamageHeroDirectly
    // that hurt the host's hero, in one state
    private static readonly (string, bool)[] StabEnd =
        [("ScreenFlash", true), ("DamageHeroDirectly", true), ("CancelCameraShake", true)];

    // the Phantom's Dragoon Down (_135248, frame 47945): her dive landing's flash and shake, hit or not
    private static readonly (string, bool)[] DragoonDown =
        [("AudioPlayRandomVoiceFromTableV2", true), ("DoCameraShake", true), ("ScreenFlash", true)];

    [Fact]
    public void The_flash_of_a_state_that_hurts_the_hero_is_its_own() => Assert.True(HitFeedback.IsOwn(StabEnd));

    // the twins' cases: still sent
    [Fact]
    public void A_dive_landing_that_may_hit_is_sent() => Assert.False(HitFeedback.IsOwn(DragoonDown));

    [Fact]
    public void A_disabled_damage_action_hurts_no_hero() =>
        Assert.False(HitFeedback.IsOwn([("ScreenFlash", true), ("DamageHeroDirectly", false)]));
}
