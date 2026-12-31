using System;
using System.Collections;
using SSMP.Ui;
using Xunit;

namespace SSMP.Tests;

public class MenuReturnTests {
    /// <summary>The game's return: a step while it saves, then its callback, then two steps of the fade.</summary>
    private static IEnumerator Return(object game, bool saved = true, bool throws = false) {
        yield return null;
        MenuReturn.Begin(game);
        if (!saved) yield break;
        yield return null;
        if (throws) throw new InvalidOperationException();
        yield return null;
    }

    [Fact]
    public void Doors_are_refused_from_the_saves_end_until_the_return_is_over() {
        var game = new object();
        var back = MenuReturn.Track(game, Return(game));
        back.MoveNext();
        Assert.False(MenuReturn.Leaving(game));  // still saving: a door then loads its room before the quit room
        back.MoveNext();
        Assert.True(MenuReturn.Leaving(game));
        back.MoveNext();
        Assert.True(MenuReturn.Leaving(game));
        Assert.False(back.MoveNext());
        Assert.False(MenuReturn.Leaving(game));
    }

    [Fact]
    public void Doors_work_again_when_the_save_failed_and_the_player_stays() {
        var game = new object();
        var back = MenuReturn.Track(game, Return(game, saved: false));
        while (back.MoveNext()) { }

        Assert.False(MenuReturn.Leaving(game));
    }

    [Fact]
    public void Doors_work_again_when_the_return_breaks_off_in_an_error() {
        var game = new object();
        var back = MenuReturn.Track(game, Return(game, throws: true));
        back.MoveNext();
        back.MoveNext();
        Assert.True(MenuReturn.Leaving(game));
        Assert.Throws<InvalidOperationException>(() => back.MoveNext());
        Assert.False(MenuReturn.Leaving(game));
    }

    [Fact]
    public void The_next_session_has_its_doors_though_the_last_return_went_down_with_its_game() {
        var last = new object();
        var back = MenuReturn.Track(last, Return(last));
        back.MoveNext();
        back.MoveNext();  // never resumed: the menu destroyed the GameManager that ran it
        Assert.True(MenuReturn.Leaving(last));
        Assert.False(MenuReturn.Leaving(new object()));
    }

    [Theory] // (0.7.4) from these the game goes on to the main menu by itself, without Quit to Menu
    [InlineData("PermaDeath", true)]
    [InlineData("End_Credits", true)]
    [InlineData("End_Credits_Scroll", true)]
    [InlineData("Cinematic_Ending_E", false)] // the ending's last values are still on their way
    [InlineData("Abyss_Cocoon", false)]
    [InlineData("Menu_Title", false)]
    public void The_games_end_is_known(string scene, bool end) => Assert.Equal(end, MenuReturn.IsGamesEnd(scene));
}
