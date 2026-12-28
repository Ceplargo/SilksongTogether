using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.2) Reviving: who lies down, who gets up and who dies, as the server decides it.</summary>
public class ReviveTests {
    [Fact]
    public void One_place_says_who_is_down() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Assert.True(rooms.IsDown(1));
        Assert.False(rooms.IsDown(2));
        rooms.GaveUp(1, Both);
        Assert.False(rooms.IsDown(1));
        rooms.Start("Ant_19", "defeatedBoneFlyerGiant", [1, 2], out _);
        rooms.Downed("Ant_19", 2);
        Assert.True(rooms.IsDown(2));
        Assert.False(rooms.IsDown(1));
    }

    [Theory]
    [InlineData(83f, 90f, false, true, true)]  // the Blue Angel's arena to her room's door
    [InlineData(-45f, 0f, false, false, true)]
    [InlineData(32f, 3f, false, true, false)]  // Bay_Fort_01: the sea's current takes a helper off the body; the boat
    [InlineData(12f, 3f, false, false, false)]  // a pond's bank: the friend stands there
    [InlineData(32.5f, -6.6f, true, false, false)]  // Aqueduct_08: maggots in the water eat the silk a revive costs
    public void Far_from_safe_ground_a_downed_player_floats(float dx, float dy, bool takesSilk, bool salt, bool floats) =>
        Assert.Equal(floats, ReviveRule.Floats(dx, dy, takesSilk, salt));

    [Theory]
    [InlineData(2.56f, 8.04f, true)]  // the Blue Angel's pool, her platform over it broken
    [InlineData(10.43f, 8.04f, false)]  // the platform still there
    [InlineData(6.5f, 8.04f, false)]  // a shallow bank: a swimmer beside it reaches the body
    public void Safe_ground_deep_under_water_is_no_place_to_lie(float groundY, float surfaceY, bool sinks) =>
        Assert.Equal(sinks, ReviveRule.Sinks(groundY, surfaceY));

    private const string Here = "Aqueduct_08", There = "Tut_01", Boss = "Ant_19";

    private static PlayerAt[] At(params (ushort Id, string Scene)[] players) =>
        players.Select(p => new PlayerAt(p.Id, p.Scene)).ToArray();

    private static readonly PlayerAt[] Both = At((1, Here), (2, Here));

    private static void Is(FightOutcome? outcome, OutcomeKind kind, params ushort[] players) {
        Assert.NotNull(outcome);
        Assert.Equal(kind, outcome.Kind);
        Assert.Equal(players, outcome.Players);
    }

    [Fact]
    public void A_player_with_a_friend_in_the_room_lies_down() =>
        Is(new FightRooms().Downed(Here, 1, true, Both), OutcomeKind.Down, 1);

    [Fact]
    public void A_friend_in_another_room_only_is_no_help() =>
        Is(new FightRooms().Downed(Here, 1, true, At((1, Here), (2, There))), OutcomeKind.Died, 1);

    [Fact]
    public void Both_down_both_die() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Is(rooms.Downed(Here, 2, true, Both), OutcomeKind.Died, 2, 1);
        Assert.Empty(rooms.DownIn(Here));
    }

    [Fact]
    public void A_player_who_dies_at_once_takes_the_last_downed_one_along() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Is(rooms.Downed(There, 2, false, At((1, Here), (2, There))), OutcomeKind.Died, 2, 1);
    }

    [Fact]
    public void With_a_third_standing_elsewhere_the_downed_one_goes_on_waiting() {
        var rooms = new FightRooms();
        var three = At((1, Here), (2, Here), (3, There));
        rooms.Downed(Here, 1, true, three);
        Is(rooms.Downed(Here, 2, true, three), OutcomeKind.Died, 2);
        Assert.Equal(new ushort[] { 1 }, rooms.DownIn(Here));
    }

    [Fact]
    public void A_death_at_once_with_a_friend_beside_leaves_nobody_down() {
        // that player's game saw no friend and died; the server must not hold them as down
        var rooms = new FightRooms();
        Is(rooms.Downed(Here, 1, false, Both), OutcomeKind.Died, 1);
        Assert.Null(rooms.Revive(Here, 1, 2, Both));
    }

    [Fact]
    public void A_second_death_call_while_down_changes_nothing() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Assert.Null(rooms.Downed(Here, 1, true, Both));
        Assert.Equal(new ushort[] { 1 }, rooms.DownIn(Here));
    }

    [Fact]
    public void A_friend_gets_them_up_once() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Is(rooms.Revive(Here, 1, 2, Both), OutcomeKind.Revived, 1, 2);
        Assert.Null(rooms.Revive(Here, 1, 2, Both));  // a second friend at the same moment pays nothing
        Is(rooms.Downed(Here, 1, true, Both), OutcomeKind.Down, 1);
    }

    [Fact]
    public void Nobody_revives_from_another_room_or_while_down_or_themselves() {
        var rooms = new FightRooms();
        var three = At((1, Here), (2, Here), (3, There));
        rooms.Downed(Here, 1, true, three);
        Assert.Null(rooms.Revive(Here, 1, 3, three));
        Assert.Null(rooms.Revive(Here, 1, 1, three));
        var four = At((1, Here), (2, Here), (3, Here));
        rooms.Downed(Here, 2, true, four);
        Assert.Null(rooms.Revive(Here, 1, 2, four));
        Is(rooms.Revive(Here, 1, 3, four), OutcomeKind.Revived, 1, 3);
    }

    [Fact]
    public void The_wait_ends_in_the_usual_death() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Is(rooms.GaveUp(1, Both), OutcomeKind.Died, 1);
        Assert.Empty(rooms.DownIn(Here));
    }

    [Fact]
    public void A_wait_that_ends_just_after_the_revive_kills_nobody() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        rooms.Revive(Here, 1, 2, Both);
        Assert.Null(rooms.GaveUp(1, Both));
    }

    [Fact]
    public void The_reviver_leaving_the_room_ends_nothing() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Assert.Empty(rooms.Left(2, There));
        Assert.Equal(new ushort[] { 1 }, rooms.DownIn(Here));
        Is(rooms.Revive(Here, 1, 2, Both), OutcomeKind.Revived, 1, 2);  // and back
    }

    [Fact]
    public void The_last_standing_friend_quitting_ends_the_wait() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Is(rooms.Gone(2, At((1, Here))), OutcomeKind.Died, 1);
    }

    [Fact]
    public void One_of_two_standing_friends_quitting_does_not() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, At((1, Here), (2, Here), (3, There)));
        Assert.Null(rooms.Gone(2, At((1, Here), (3, There))));
        Assert.Equal(new ushort[] { 1 }, rooms.DownIn(Here));
    }

    [Fact]
    public void A_downed_player_who_quits_is_down_no_more() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        Assert.Null(rooms.Gone(1, At((2, Here))));
        Assert.Empty(rooms.DownIn(Here));
    }

    [Fact]
    public void A_downed_player_whose_game_changes_room_is_down_no_more() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        rooms.Left(1, There);
        Assert.Empty(rooms.DownIn(Here));
    }

    [Fact]
    public void In_a_boss_fight_a_friend_gets_a_watcher_up_again_and_again() {
        var rooms = new FightRooms();
        var both = At((1, Boss), (2, Boss));
        rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out _);
        for (var i = 0; i < 2; i++) {
            Is(rooms.Downed(Boss, 1, true, both), OutcomeKind.Watch, 1);
            Assert.Equal(new ushort[] { 1 }, rooms.DownIn(Boss));
            Is(rooms.Revive(Boss, 1, 2, both), OutcomeKind.Revived, 1, 2);
        }

        // up again, the first one keeps the fight going when the second goes down
        Is(rooms.Downed(Boss, 2, true, both), OutcomeKind.Watch, 2);
    }

    [Fact]
    public void A_boss_fight_has_no_giving_up() {
        var rooms = new FightRooms();
        rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out _);
        rooms.Downed(Boss, 1, true, At((1, Boss), (2, Boss)));
        Assert.Null(rooms.GaveUp(1, At((1, Boss), (2, Boss))));
        Is(rooms.BossDefeated(Boss), OutcomeKind.Won, 1);
    }

    // (0.7.2) A boss left alive: the server ends that fight without a word, and drops one who walks out of a running one.
    // The player's own game has to see it the same way, or they lie with no countdown and no way to give up.
    private static readonly PlayerAt[] Three = At((1, Boss), (2, Boss), (3, Boss));

    private static (FightRooms Server, OwnFight Own) Fight(ushort self, params ushort[] fighters) {
        var rooms = new FightRooms();
        rooms.Start(Boss, "defeatedBoneFlyerGiant", fighters, out _);
        var own = new OwnFight();
        own.Start(Boss, self, fighters, 1);
        return (rooms, own);
    }

    [Fact]
    public void Back_at_a_boss_everyone_left_alive_a_downed_player_waits_30_seconds() {
        var (rooms, own) = Fight(1, 1, 2);
        rooms.Left(1);
        own.EnterRoom(There);
        rooms.Left(2);
        Is(rooms.Downed(Boss, 1, true, At((1, Boss), (2, Boss))), OutcomeKind.Down, 1);
        Assert.False(own.In(Boss));
        Is(rooms.GaveUp(1, At((1, Boss), (2, Boss))), OutcomeKind.Died, 1);
    }

    [Fact]
    public void Back_in_a_running_fight_a_downed_player_waits_30_seconds_whoever_leaves_it_after() {
        var (rooms, own) = Fight(1, 1, 2, 3);
        rooms.Left(1);
        own.EnterRoom(There);
        Is(rooms.Downed(Boss, 1, true, Three), OutcomeKind.Down, 1);
        Assert.False(own.In(Boss));
        Assert.Empty(rooms.Left(2));
        var (scene, off) = Assert.Single(rooms.Left(3));  // the last fighter walks out alive: the room hears it, and the wait goes on
        Assert.Equal(Boss, scene);
        Is(off, OutcomeKind.Off);
        Is(rooms.GaveUp(1, At((1, Boss), (2, There), (3, There))), OutcomeKind.Died, 1);
    }

    [Fact]
    public void One_who_comes_in_hears_whether_the_rooms_fight_is_on() {
        var rooms = new FightRooms();
        Assert.Null(rooms.News(Boss));  // no fight there yet: no word
        rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out var started);
        Is(rooms.News(Boss), OutcomeKind.On);
        Assert.Equal(started, rooms.News(Boss)!.Word);
        rooms.Left(1);
        Is(rooms.News(Boss), OutcomeKind.On);
        var (_, off) = Assert.Single(rooms.Left(2));
        Is(rooms.News(Boss), OutcomeKind.Off);
        Assert.Equal(off.Word, rooms.News(Boss)!.Word);
        Assert.True(off.Word > started);
        rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out var again);
        Assert.True(again > off.Word);
        Assert.True(rooms.BossDefeated(Boss)!.Word > again);
        Is(rooms.News(Boss), OutcomeKind.Off);
    }

    [Fact]
    public void A_late_player_knows_a_fight_is_on_and_is_no_fighter_of_it() {
        var own = new OwnFight();
        own.Told(Boss, true, 1);
        Assert.True(own.On(Boss));
        Assert.False(own.On(There));
        Assert.False(own.In(Boss));
        own.Told(Boss, false, 2);
        Assert.False(own.On(Boss));
    }

    [Fact]
    public void The_last_fighter_gone_ends_the_fight_in_a_downed_players_own_game() {
        var (_, own) = Fight(1, 1, 2);
        own.EnterRoom(Boss);
        Assert.True(own.In(Boss));
        own.Told(Boss, false, 2);
        Assert.False(own.In(Boss));
        Assert.Null(own.Scene);
    }

    [Fact]
    public void A_word_sent_again_late_undoes_no_newer_one() {
        var own = new OwnFight();
        own.Start(Boss, 1, [1, 2], 3);
        own.Told(Boss, false, 2);  // the end of the fight before this one, lost and sent again
        Assert.True(own.On(Boss) && own.In(Boss));
        own.Told(Boss, false, 4);
        own.Told(Boss, true, 3);
        Assert.False(own.On(Boss));
        own.Told(There, true, 1);  // each room counts its own
        Assert.True(own.On(There));
    }

    [Fact]
    public void A_win_or_a_lost_connection_leaves_no_fight_on() {
        var (_, own) = Fight(1, 1, 2);
        own.End();
        Assert.False(own.On(Boss));
        own.Told(There, true, 5);
        own.Forget();
        Assert.False(own.On(There));
        own.Told(There, true, 1);  // the next server counts from the start
        Assert.True(own.On(There));
    }

    [Fact]
    public void One_who_walked_out_still_knows_which_fight_a_win_ends() {
        var (_, own) = Fight(1, 1, 2);
        own.EnterRoom(There);
        Assert.Equal(Boss, own.Scene);
        own.End();
        Assert.Null(own.Scene);
    }

    [Fact]
    public void The_same_room_loaded_again_is_no_way_out_as_on_the_server() {
        var (rooms, own) = Fight(1, 1, 2);
        rooms.Left(1, Boss);
        own.EnterRoom(Boss);
        Is(rooms.Downed(Boss, 1, true, At((1, Boss), (2, Boss))), OutcomeKind.Watch, 1);
        Assert.True(own.In(Boss));
    }

    [Fact]
    public void A_fighter_who_stays_or_fights_again_is_in_the_fight_there_only() {
        var (_, own) = Fight(1, 1, 2);
        Assert.True(own.In(Boss));
        Assert.False(own.In(There));
        own.EnterRoom(There);
        own.Start(Boss, 1, [1, 2], 2);
        Assert.True(own.In(Boss));
        own.Start(Boss, 3, [1, 2], 3);
        Assert.False(own.In(Boss));  // came in after its start
    }

    [Fact]
    public void A_player_down_as_a_fight_starts_around_them_watches_it() {
        var rooms = new FightRooms();
        var both = At((1, Boss), (2, Boss));
        rooms.Downed(Boss, 1, true, both);
        rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out _);
        Is(rooms.Downed(Boss, 2, true, both), OutcomeKind.Wiped, 1, 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_fights_end_takes_one_who_lay_in_its_room_without_fighting(bool won) {
        var rooms = new FightRooms();
        var three = At((1, Boss), (2, Boss), (3, Boss));
        rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out _);
        Is(rooms.Downed(Boss, 3, true, three), OutcomeKind.Down, 3);
        rooms.Downed(Boss, 1, true, three);
        if (won) Is(rooms.BossDefeated(Boss), OutcomeKind.Won, 1, 3);
        else Is(rooms.Downed(Boss, 2, true, three), OutcomeKind.Wiped, 1, 2, 3);
        Assert.Empty(rooms.DownIn(Boss));
    }

    [Fact]
    public void A_stopped_server_forgets_its_players() {
        var rooms = new FightRooms();
        rooms.Downed(Here, 1, true, Both);
        rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out _);
        rooms.Clear();
        Assert.Empty(rooms.DownIn(Here));
        Assert.True(rooms.Start(Boss, "defeatedBoneFlyerGiant", new ushort[] { 1, 2 }, out _));
    }

    [Fact]
    public void A_hold_counts_only_unbroken_time_and_fires_once() {
        var hold = new HoldTimer(3f);
        for (var i = 0; i < 5; i++) Assert.False(hold.Step(true, 0.5f));
        Assert.False(hold.Step(false, 0.5f));  // let go: from zero again
        Assert.Equal(0f, hold.Held);
        for (var i = 0; i < 5; i++) Assert.False(hold.Step(true, 0.5f));
        Assert.True(hold.Step(true, 0.5f));
        Assert.False(hold.Step(true, 0.5f));
    }

    [Theory]
    [InlineData(1.5f, 0.5f, true)]
    [InlineData(-1.5f, -0.5f, true)]
    [InlineData(2.5f, 0f, false)]
    [InlineData(0.8f, -2.1f, true)]  // from a floating platform down to one who floats beside it
    [InlineData(0f, 3f, false)]
    public void Beside_means_within_reach_on_their_level(float dx, float dy, bool beside) =>
        Assert.Equal(beside, ReviveRule.Beside(dx, dy));
}
