using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class EarlyUpdatesTests {
    private readonly EarlyUpdates _early = new();

    private string? Line(params ushort[] inState) => _early.Line(inState, id => $"Enemy {id}", 10.1f);

    [Fact]
    public void Each_enemy_once_with_what_was_thrown_away_and_how_early() {
        _early.Note(1, "health", 10f);
        _early.Note(1, "death", 10.05f);
        _early.Note(1, "health", 10.07f);
        _early.Note(2, "switched off", 10.08f);
        Assert.Equal("Enemy 1 (1): health x2, death x1, from 0.10 s before; Enemy 2 (2): switched off x1, from 0.02 s before",
            Line(1, 2));
        Assert.Null(Line(1, 2));
    }

    [Fact]
    public void Another_rooms_enemy_is_left_out() {
        _early.Note(1, "health", 10f);
        Assert.Null(Line(2));
    }

    [Fact]
    public void What_came_before_the_room_was_left_is_not_the_next_rooms() {
        _early.Note(1, "health", 10f);
        _early.Clear();
        Assert.Null(Line(1));
        _early.Note(1, "death", 10f);
        Assert.Contains("death x1", Line(1));
    }
}
