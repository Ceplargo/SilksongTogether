using Xunit;

namespace BossRule.Tests;

public class FilmHoldTests {
    private readonly FilmHold _hold = new();

    [Fact]
    public void A_hero_given_back_behind_the_film_is_taken_again_each_time() {
        Assert.Equal(FilmHold.Act.Nothing, _hold.Frame(film: true, playing: false, control: false));
        Assert.Equal(FilmHold.Act.Take, _hold.Frame(film: true, playing: false, control: true));
        Assert.Equal(FilmHold.Act.Take, _hold.Frame(film: true, playing: false, control: true));
    }

    [Fact]
    public void A_hero_taken_is_given_back_once_when_the_film_ends_in_its_room() {
        _hold.Frame(film: true, playing: false, control: true);
        Assert.Equal(FilmHold.Act.GiveBack, _hold.Frame(film: false, playing: true, control: false));
        Assert.Equal(FilmHold.Act.Nothing, _hold.Frame(film: false, playing: true, control: false));
    }

    [Fact]
    public void A_room_change_after_the_film_gives_its_hero_back_itself() {
        _hold.Frame(film: true, playing: false, control: true);
        Assert.Equal(FilmHold.Act.Nothing, _hold.Frame(film: false, playing: false, control: false));
        Assert.Equal(FilmHold.Act.Nothing, _hold.Frame(film: false, playing: true, control: false));
    }

    [Fact]
    public void A_hero_not_taken_here_is_never_given_back() {
        _hold.Frame(film: true, playing: false, control: false);
        Assert.Equal(FilmHold.Act.Nothing, _hold.Frame(film: false, playing: true, control: false));
    }
}
