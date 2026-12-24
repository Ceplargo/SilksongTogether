using System.Collections.Generic;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.1 World, K4) known differences, NOTES 1225: in Clover_04b a different lily pad bit in each game.
public class LilyTrapsTests {
    [Theory]
    [InlineData("Lilypad Trap Setter/Lilypad Plat (2)", "Lilypad Trap Setter (1)/Lilypad Plat (2)")]
    [InlineData("Lilypad Plat")]
    [InlineData] // no pad bites in the scene host's game: none does here either
    public void A_word_gives_back_the_biting_pads(params string[] pads) =>
        Assert.Equal(new HashSet<string>(pads), LilyTraps.Parse(LilyTraps.Word(pads)));

    [Fact]
    public void An_ask_is_no_word_of_pads() => Assert.Null(LilyTraps.Parse(LilyTraps.Ask));

    [Theory]
    [InlineData("Inactive")] // the camera far off
    [InlineData("Set Idle Pos")]
    [InlineData("Drift L")]
    [InlineData("Drift R")]
    [InlineData("Bop L")] // pushed from the side
    public void A_pad_with_nobody_on_it_is_clear(string state) => Assert.True(LilyTraps.Clear(state));

    // a pick that comes while a player stands on the pad waits until it is clear (the project, NOTES 2801)
    [Theory]
    [InlineData("Land")]
    [InlineData("Trap Antic 1")]
    [InlineData("Attack")]
    [InlineData("Dormant")] // bitten, under water
    [InlineData("Reappear")]
    [InlineData("Singing")] // only a biting pad sings (Is Enemy)
    [InlineData("Init")] // before it read its own pick (Enemy Activation)
    [InlineData("Enemy Activation")]
    public void A_pad_in_use_waits(string state) => Assert.False(LilyTraps.Clear(state));

    [Theory]
    [InlineData("Clover_04b", true)]
    [InlineData("Clover_03", false)] // its pad's "Randomise Enemy" never starts: safe in all 16 reads (NOTES 2902)
    [InlineData("Clover_02c", false)] // an SSMP entity picks there
    [InlineData("Clover_10", false)]
    [InlineData("Clover_10_web", false)]
    public void Only_the_rooms_that_differed_are_followed(string room, bool followed) =>
        Assert.Equal(followed, System.Array.IndexOf(LilyTraps.Rooms, room) >= 0);
}
