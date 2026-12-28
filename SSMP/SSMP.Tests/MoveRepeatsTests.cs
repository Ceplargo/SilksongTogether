using System.Collections.Generic;
using System.Linq;
using SSMP.Networking;
using SSMP.Networking.Packet.Data;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.3) A player's quick move (a swing, a parry, a landing) went in one unreliable message: 3 of 80
/// swings never showed at 5 % loss (NOTES 3322). Each move is numbered and goes in three sends; it plays once, in order,
/// and not late.</summary>
public class MoveRepeatsTests {
    private const ushort Player = 1;

    private static AnimationInfo Move(ushort number, byte age = 0, byte[]? info = null) =>
        new() { ClipId = 30, Frame = 0, EffectInfo = info, Number = number, Age = age };

    /// <summary>The moves of this many sends, 17 ms apart.</summary>
    private static List<List<AnimationInfo>> Sends(MoveRepeats repeats, int sends, long from = 1000) =>
        Enumerable.Range(0, sends).Select(i => repeats.Due(from + 17 * i).Select(d => d.Move).ToList()).ToList();

    private static List<ushort> Played(MoveOrder order, IEnumerable<IEnumerable<AnimationInfo>> sends, long from = 1000) =>
        sends.SelectMany((moves, i) => moves.Where(m => order.Takes(m, from + 17 * i))).Select(m => m.Number).ToList();

    [Theory]
    [InlineData(new int[0], 1)]
    [InlineData(new[] { 0 }, 1)]
    [InlineData(new[] { 0, 1 }, 1)]
    [InlineData(new[] { 1, 2 }, 1)]
    [InlineData(new[] { 0, 1, 2 }, 0)]
    public void A_move_plays_once_while_one_of_its_three_sends_comes(int[] lost, int plays) {
        var repeats = new MoveRepeats();
        repeats.Note(Player, Move(7));
        var sends = Sends(repeats, 5);
        Assert.Equal([1, 1, 1, 0, 0], sends.Select(s => s.Count));
        Assert.Equal(plays, Played(new MoveOrder(), sends.Where((_, i) => !lost.Contains(i))).Count);
    }

    [Fact]
    public void The_next_move_plays_after_one_lost_whole() {
        var order = new MoveOrder();
        Assert.True(order.Takes(Move(7), 1000));
        Assert.True(order.Takes(Move(9), 1100));
    }

    [Fact]
    public void A_message_that_comes_twice_plays_once() {
        var order = new MoveOrder();
        Assert.True(order.Takes(Move(7), 1000));
        Assert.False(order.Takes(Move(7), 1000));
    }

    [Fact]
    public void An_older_move_never_plays_after_a_newer_one() {
        var order = new MoveOrder();
        Assert.True(order.Takes(Move(8), 1000));
        Assert.False(order.Takes(Move(7), 1010));
    }

    [Fact]
    public void A_swing_and_its_parry_come_together_and_in_order_when_the_swing_s_first_send_is_lost() {
        var repeats = new MoveRepeats();
        repeats.Note(Player, Move(7));
        repeats.Due(1000);  // lost
        repeats.Note(Player, Move(8));
        Assert.Equal([7, 8], Played(new MoveOrder(), [repeats.Due(1017).Select(d => d.Move)]));
    }

    [Fact]
    public void The_number_goes_on_over_its_wrap() {
        var order = new MoveOrder();
        Assert.Equal([65534, 65535, 0, 1],
            Played(order, [[Move(65534)], [Move(65535)], [Move(65535), Move(0)], [Move(0), Move(1)]]));
    }

    [Fact]
    public void A_player_not_seen_for_a_while_plays_whatever_its_number_is_by_then() {
        // it made its moves in another room: more than half the numbers can lie between
        var order = new MoveOrder();
        Assert.True(order.Takes(Move(5), 1000));
        Assert.True(order.Takes(Move(40000), 1000 + MoveOrder.KeepMs));
    }

    [Fact]
    public void A_repeat_too_late_to_show_does_not_play() {
        var order = new MoveOrder();
        Assert.False(order.Takes(Move(7, (byte) (MoveOrder.LateMs + 1)), 1000));
        Assert.True(order.Takes(Move(7, (byte) MoveOrder.LateMs), 1000));
    }

    [Fact]
    public void A_repeat_says_how_long_after_the_first_send_it_goes() {
        var repeats = new MoveRepeats();
        repeats.Note(Player, Move(7));
        Assert.Equal([0, 17, 34], Sends(repeats, 3).Select(s => (int) s[0].Age));
    }

    [Fact]
    public void The_server_s_relay_adds_its_own_wait_to_the_age_it_got() {
        var repeats = new MoveRepeats();
        repeats.Note(Player, Move(7, 34));
        Assert.Equal([34, 51, 68], Sends(repeats, 3).Select(s => (int) s[0].Age));
    }

    [Fact]
    public void An_age_past_a_byte_stays_at_its_top() {
        var repeats = new MoveRepeats();
        repeats.Note(Player, Move(7, 200));
        repeats.Due(1000);
        Assert.Equal(255, repeats.Due(2000)[0].Move.Age);
    }

    [Fact]
    public void A_repeat_carries_the_whole_move() {
        var repeats = new MoveRepeats();
        repeats.Note(Player, new AnimationInfo { ClipId = 31, Frame = 4, EffectInfo = [1, 2], Number = 7 });
        repeats.Due(1000);
        var (player, move) = Assert.Single(repeats.Due(1017));
        Assert.Equal((Player, 31, 4, 7), (player, move.ClipId, move.Frame, move.Number));
        Assert.Equal([1, 2], move.EffectInfo);
    }

    [Fact]
    public void A_room_change_ends_the_repeats_and_keeps_a_move_not_sent_yet_for_one_send() {
        // the first clip in a new room is noted just before the room's own message, which clears
        var repeats = new MoveRepeats();
        repeats.Note(Player, Move(7));
        repeats.Due(1000);
        repeats.Note(Player, Move(8));
        repeats.EndRepeats();
        Assert.Equal([[8], [], []], Sends(repeats, 3).Select(s => s.Select(m => (int) m.Number)));
    }

    [Fact]
    public void One_player_s_room_change_leaves_the_other_players_repeats() {
        var repeats = new MoveRepeats();
        repeats.Note(1, Move(7));
        repeats.Note(2, Move(3));
        repeats.Due(1000);
        repeats.EndRepeats(1);
        Assert.Equal([(2, 3)], repeats.Due(1017).Select(d => ((int) d.Player, (int) d.Move.Number)));
    }

    [Fact]
    public void Nothing_is_left_after_the_connection_ends() {
        var repeats = new MoveRepeats();
        repeats.Note(Player, Move(7));
        repeats.Clear();
        Assert.Empty(repeats.Due(1000));
    }

    [Fact]
    public void A_move_s_number_and_age_go_through_the_message() {
        var sent = new PlayerUpdate { Id = Player };
        sent.UpdateTypes.Add(PlayerUpdateType.Animation);
        sent.AnimationInfos.Add(Move(0x1234, 51, [9]));
        sent.AnimationInfos.Add(Move(0x1235));
        var packet = new Networking.Packet.Packet();
        sent.WriteData(packet);

        var got = new PlayerUpdate();
        got.ReadData(new Networking.Packet.Packet(packet.ToArray()));
        Assert.Equal([(0x1234, 51), (0x1235, 0)], got.AnimationInfos.Select(m => ((int) m.Number, (int) m.Age)));
        Assert.Equal([9], got.AnimationInfos[0].EffectInfo);
    }
}
