using System;
using System.Collections.Concurrent;
using System.Threading;
using Xunit;

namespace BossRule.Tests;

public class FightRoomsTests {
    [Fact]
    public void A_leave_on_another_thread_while_fights_start_breaks_nothing() {
        // SSMP handles packets on its network thread, and a timed-out player's leave on that player's send thread
        var rooms = new FightRooms();
        var errors = new ConcurrentQueue<Exception>();

        Thread Run(Action<int> step) {
            var thread = new Thread(() => {
                try {
                    for (var i = 0; i < 5_000; i++) step(i);
                } catch (Exception e) {
                    errors.Enqueue(e);
                }
            });
            thread.Start();
            return thread;
        }

        var starts = Run(i => rooms.Start($"Room_{i}", "flag", new ushort[] { 1, 2 }, out _));
        var leaves = Run(_ => rooms.Left(1));
        Assert.True(starts.Join(TimeSpan.FromSeconds(60)) && leaves.Join(TimeSpan.FromSeconds(60)), "a thread hung");
        Assert.Empty(errors);
    }

    [Fact]
    public void A_leave_ends_the_fights_it_empties_in_other_rooms_only() {
        var rooms = new FightRooms();
        rooms.Start("Ant_19", "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out _);
        rooms.Start("Library_13", "defeatedTrobbio", new ushort[] { 1 }, out _);
        Assert.Equal(OutcomeKind.Watch, rooms.Downed("Ant_19", 2)!.Kind);
        var ended = rooms.Left(1, stillIn: "Library_13");
        var (scene, outcome) = Assert.Single(ended);
        Assert.Equal("Ant_19", scene);
        Assert.Equal(OutcomeKind.Wiped, outcome.Kind);
        Assert.Equal(new ushort[] { 2 }, outcome.Players);
        Assert.Equal(OutcomeKind.Won, rooms.BossDefeated("Library_13")!.Kind);
    }

    [Fact]
    public void A_quit_while_down_is_for_good_only_where_a_death_is() {
        var rooms = new FightRooms();
        PlayerAt[] here = [new(1, "Memory"), new(2, "Memory")];
        rooms.Downed("Memory", 1, waits: true, here, forGood: false);
        Assert.True(rooms.IsDown(1));
        Assert.False(rooms.Dying(1));  // a memory's death is harmless, in a Steel Soul save too
        rooms.Revive("Memory", 1, 2, here);

        rooms.Start("Memory", "flag", new ushort[] { 1, 2 }, out _);
        rooms.Downed("Memory", 1, waits: true, here, forGood: false);
        Assert.True(rooms.IsDown(1));
        Assert.False(rooms.Dying(1));  // and in a boss fight there
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_death_for_good_waits_for_nobody_and_a_quit_right_after_it_undoes_nothing(bool fight) {
        var rooms = new FightRooms();
        PlayerAt[] here = [new(1, "Ant_19"), new(2, "Ant_19")];
        if (fight) rooms.Start("Ant_19", "flag", new ushort[] { 1, 2 }, out _);
        rooms.Downed("Ant_19", 1, waits: false, here, forGood: true);
        Assert.True(rooms.Dying(1));
        Assert.Null(rooms.Revive("Ant_19", 1, 2, here));

        rooms.BossDefeated("Ant_19");
        Assert.True(rooms.Dying(1));  // a win undoes it neither
        rooms.Gone(1, [here[1]]);
        Assert.False(rooms.Dying(1));  // the next to join may get this id
    }
}
