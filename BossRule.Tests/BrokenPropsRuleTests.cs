using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.1 world) A room's broken props, told to a player who comes in.</summary>
public class BrokenPropsRuleTests {
    [Fact]
    public void AnAnswerReadsBackAsItWasWritten() {
        var broken = new[] { ("pot (1)", 12.25f, -3.5f), ("a|b", 0f, 100.125f) };
        var read = BrokenPropsRule.Read(Assert.Single(BrokenPropsRule.Write("Ann", broken)));
        Assert.Equal("Ann", read!.Value.Asker);
        Assert.Equal(broken, read.Value.Broken);
    }

    [Theory]
    [InlineData("NonBouncer,ObjectBounce,SpinSelf", true)]  // the bay's cave lamps
    [InlineData("SpinSelf,CogRollThenFallOver,ObjectBounce", true)]  // its ships' cogs
    [InlineData("", true)]
    [InlineData("ObjectBounce,SpinSelf,CollectableItemPickup", false)]
    [InlineData("ObjectBounce,DamageHero", false)]
    public void Only_a_piece_that_bounces_spins_or_rolls_is_debris(string scripts, bool debris) =>
        Assert.Equal(debris, BrokenPropsRule.Debris(scripts.Split(',', System.StringSplitOptions.RemoveEmptyEntries)));

    [Fact]
    public void NothingBrokenStillAnswers() {
        var read = BrokenPropsRule.Read(Assert.Single(BrokenPropsRule.Write("Ann", [])));
        Assert.Equal("Ann", read!.Value.Asker);
        Assert.Empty(read.Value.Broken);
    }

    [Fact]
    public void AFullRoomGoesInShortMessagesAndLosesNone() {
        var broken = Enumerable.Range(0, 90).Select(i => ($"brk_barrel_long_name ({i})", i * 1.5f, 8f)).ToArray();
        var sent = BrokenPropsRule.Write("Ann", broken);
        Assert.True(sent.Count > 1);
        Assert.All(sent, s => Assert.True(s.Length <= BrokenPropsRule.Longest + 60));
        Assert.Equal(broken, sent.SelectMany(s => BrokenPropsRule.Read(s)!.Value.Broken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ann\tpot")]
    [InlineData("Ann\tx|1|pot")]
    public void AnythingElseReadsAsNothing(string text) => Assert.Null(BrokenPropsRule.Read(text));

    [Theory]
    [InlineData("pot", 10f, 0)]     // two of one name: the one that stood there
    [InlineData("pot", 10.8f, 1)]
    [InlineData("pot", 14f, -1)]    // none of its name near enough
    [InlineData("crate", 10f, 2)]   // another name in the same place
    [InlineData("jar", 10f, -1)]
    public void ASentPropIsTheOneOfItsNameThatStoodThere(string name, float x, int index) =>
        Assert.Equal(index, BrokenPropsRule.Pick([("pot", 10f, 5f), ("pot", 10.9f, 5f), ("crate", 10f, 5f)], (name, x, 5f)));

    [Theory]
    [InlineData(true, 1)]   // an airship's hidden original has its wheel in the same place (0.7.3, NOTES 3667)
    [InlineData(false, 0)]  // nothing there can be shown broken: the nearest, whose reason is logged
    public void AHiddenWholePropGivesWayToOneThatCanBeShown(bool second, int index) =>
        Assert.Equal(index, BrokenPropsRule.Pick([("Wheel", 90f, 22f), ("Wheel", 90f, 22.3f)], ("Wheel", 90f, 22f), i => i == 1 && second));

    [Fact]
    public void A_ship_made_anew_mid_bob_has_the_wheel_it_had() {
        (string, float, float)[] listed = [("Pot", 90.6f, 22.8f), ("Wheel", 90.648f, 22.252f), ("Wheel", 140f, 22.8f)];
        Assert.Equal(-1, BrokenPropsRule.Pick(listed, ("Wheel", 90.648f, 22.842f)));
        Assert.Equal(1, BrokenPropsRule.Pick(listed, ("Wheel", 90.648f, 22.842f), reach: BrokenPropsRule.Bob));
    }
}
