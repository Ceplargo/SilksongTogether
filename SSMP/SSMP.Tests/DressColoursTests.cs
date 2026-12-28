using System.Collections.Generic;
using SSMP.Game;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.3) Who gets which dress colour: the host red, then the first of blue, green and yellow nobody wears.</summary>
public class DressColoursTests {
    private readonly Dictionary<string, byte> _had = [];
    private readonly Dictionary<string, byte> _worn = [];

    private byte Join(string player) =>
        _worn[player] = DressColours.Pick(player, player == "host", _had, _worn.Values);

    [Fact]
    public void Four_players_are_red_blue_green_and_yellow() {
        Assert.Equal(DressColours.Red, Join("host"));
        Assert.Equal(DressColours.Blue, Join("a"));
        Assert.Equal(DressColours.Green, Join("b"));
        Assert.Equal(DressColours.Yellow, Join("c"));
    }

    [Fact]
    public void A_new_player_gets_the_first_free_colour() {
        foreach (var player in new[] { "host", "a", "b" }) Join(player);
        _worn.Remove("a");
        Assert.Equal(DressColours.Blue, Join("c"));
    }

    [Fact]
    public void One_who_comes_back_gets_their_old_colour() {
        foreach (var player in new[] { "host", "a", "b" }) Join(player);
        _worn.Remove("a");
        _worn.Remove("b");
        Assert.Equal(DressColours.Green, Join("b"));
        Assert.Equal(DressColours.Blue, Join("a"));
    }

    [Fact]
    public void One_whose_old_colour_is_taken_gets_the_first_free_and_keeps_that() {
        Join("host");
        Join("a");
        _worn.Remove("a");
        Join("b");
        Assert.Equal(DressColours.Green, Join("a"));
        _worn.Remove("a");
        _worn.Remove("b");
        Assert.Equal(DressColours.Green, Join("a"));
    }

    [Fact]
    public void A_fifth_player_is_red_until_they_join_with_one_free() {
        foreach (var player in new[] { "host", "a", "b", "c" }) Join(player);
        Assert.Equal(DressColours.Red, Join("d"));
        _worn.Remove("d");
        _worn.Remove("b");
        Assert.Equal(DressColours.Green, Join("d"));
    }

    [Fact]
    public void The_others_hear_of_the_colour_with_the_player_who_connects() {
        var packet = new Packet();
        new PlayerConnect { Id = 7, Username = "a", Dress = DressColours.Green }.WriteData(packet);
        var read = new PlayerConnect();
        read.ReadData(new Packet(packet.ToArray()));
        Assert.Equal("a", read.Username);
        Assert.Equal(DressColours.Green, read.Dress);
    }
}
