using Xunit;

namespace BossRule.Tests;

public class StartleRuleTests {
    [Theory]
    [InlineData("Garmond Fighter", "Defeated NPC", true)]
    [InlineData("Garmond Fighter(Clone)", "Victory NPC", true)]
    [InlineData("Garmond Fighter", "Citadel Library NPC", false)]
    [InlineData("Garmond Scene", "Defeated NPC", false)]
    [InlineData(null, "Victory NPC", false)]
    public void HeIsKnownByHisBodyAndHisTalk(string? body, string npc, bool his) => Assert.Equal(his, StartleRule.Is(body, npc));

    [Theory]
    [InlineData("Garmond Fighter(Clone)", "Tk2dPlayAnimationWait", true)]
    [InlineData("Garmond Fighter(Clone)", "Tk2dPlayAnimationWithEvents", true)]
    [InlineData("Bay Pirate Boss(Clone)", "Tk2dPlayAnimationWait", true)]  // the Pirate Captain's talks (0.7.3)
    [InlineData("Garmond Fighter(Clone)", "Wait", false)]
    [InlineData("Garmond Fighter", "Tk2dPlayAnimationWait", false)]
    [InlineData(null, "Tk2dPlayAnimationWait", false)]
    public void OnlyACopyLeavesOutTheWaitsForItsBody(string? body, string action, bool leaves) =>
        Assert.Equal(leaves, StartleRule.LeavesOut(body, action));
}
