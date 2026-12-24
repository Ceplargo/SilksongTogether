using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SSMP.Game.Client.Save;
using Xunit;
using Slot = SSMP.Game.Client.Save.Loadout.Slot;

namespace SSMP.Tests;

public class LoadoutTests {
    private static readonly Dictionary<string, List<Slot>> Crests = new() {
        ["Reaper"] = [new("Straight Pin", true), new("", true), new("", false)],
        ["Cloakless"] = []
    };
    private static readonly Dictionary<string, Slot> Floating = new() { ["Defend1"] = new("Flintstone", true) };

    [Fact]
    public void A_loadout_reads_back_as_written() {
        var (crests, floating) = Loadout.Decode(Loadout.Encode(Crests, Floating));

        Assert.Equal(["Cloakless", "Reaper"], crests.Keys.OrderBy(k => k));
        Assert.Equal(Crests["Reaper"], crests["Reaper"]);
        Assert.Empty(crests["Cloakless"]);
        Assert.Equal(Floating, floating);
    }

    [Fact]
    public void The_same_loadout_in_another_order_is_the_same_bytes() {
        var turned = Crests.Reverse().ToDictionary(p => p.Key, p => p.Value);

        Assert.NotEmpty(Loadout.Encode(Crests, Floating));
        Assert.Equal(Loadout.Encode(Crests, Floating), Loadout.Encode(turned, Floating));
    }

    [Fact]
    public void Bytes_it_did_not_write_throw() {
        var cut = Loadout.Encode(Crests, Floating).SkipLast(3).ToArray();

        Assert.ThrowsAny<IOException>(() => Loadout.Decode(cut));
        Assert.Throws<InvalidDataException>(() => Loadout.Decode([99, 0, 0]));
        Assert.ThrowsAny<IOException>(() => Loadout.Decode([]));
    }

    [Fact]
    public void Kept_slots_go_on_as_they_were() =>
        Assert.Equal(Crests["Reaper"], Loadout.Fit(Crests["Reaper"], Shut(3), (_, _) => true));

    [Fact]
    public void A_tool_not_owned_leaves_its_slot_empty_and_open() =>
        Assert.Equal([new("", true), new("", true), new("", false)], Loadout.Fit(Crests["Reaper"], Shut(3), (_, _) => false));

    [Fact]
    public void A_tool_kept_twice_goes_on_once() =>
        Assert.Equal([new("Pin", true), new("", true)], Loadout.Fit([new("Pin", true), new("Pin", true)], Shut(2), (_, _) => true));

    [Fact]
    public void A_crest_with_fewer_slots_drops_the_rest_and_one_with_more_keeps_its_own() {
        Assert.Equal([new("Straight Pin", true)], Loadout.Fit(Crests["Reaper"], Shut(1), (_, _) => true));
        Assert.Equal([new("Pin", true), new("", true)],
            Loadout.Fit([new("Pin", true)], [new("", false), new("", true)], (_, _) => true));
    }

    [Theory]
    [InlineData("CurrentCrestID", true, true)]
    [InlineData("PreviousCrestID", true, true)]
    [InlineData("CurrentCrestID", false, false)]
    [InlineData("geo", true, false)]
    public void A_lent_crest_stays_home(string field, bool lent, bool stays) => Assert.Equal(stays, Loadout.StaysHome(field, lent));

    [Fact]
    public void Nothing_goes_out_before_the_join_nor_after_leaving() {
        var (watch, data) = (new LoadoutWatch(), new object());

        Assert.Null(watch.Change(data, () => [1]));
        watch.Joined(data, [1]);
        watch.Left();
        Assert.Null(watch.Change(data, () => []));
    }

    [Fact]
    public void The_menus_new_PlayerData_sends_nothing() {
        var watch = new LoadoutWatch();
        watch.Joined(new object(), [1]);

        Assert.Null(watch.Change(new object(), () => []));
    }

    [Fact]
    public void A_change_goes_out_once_and_an_emptied_loadout_is_one() {
        var (watch, data) = (new LoadoutWatch(), new object());
        watch.Joined(data, [1]);

        Assert.Null(watch.Change(data, () => [1]));
        Assert.Equal([], watch.Change(data, () => [])!);
        Assert.Null(watch.Change(data, () => []));
    }

    [Fact]
    public void A_loadout_waits_for_the_hosts_game_and_the_first_one_before_it_is_kept() {
        var holds = new LoadoutHolds();
        var stores = Stores([3]);
        holds.Hold("friend", [1]);
        var number = holds.Hold("friend", [2]);

        Assert.Equal([1], holds.ForDisk(stores, 7)["friend"][7]);
        Assert.Equal([9], holds.ForDisk(stores, 7)["friend"][8]);
        Assert.Equal([3], stores["friend"][7]);
        holds.Settle(number - 1);
        Assert.Equal([1], holds.ForDisk(stores, 7)["friend"][7]);
        holds.Settle(number);
        Assert.Equal([3], holds.ForDisk(stores, 7)["friend"][7]);
    }

    [Fact]
    public void A_first_loadout_still_waiting_is_left_out() {
        var holds = new LoadoutHolds();
        holds.Hold("friend", null);

        Assert.False(holds.ForDisk(Stores([3]), 7)["friend"].ContainsKey(7));
    }

    private static List<Slot> Shut(int count) => Enumerable.Repeat(new Slot("", false), count).ToList();

    private static Dictionary<string, Dictionary<ushort, byte[]>> Stores(byte[] loadout) =>
        new() { ["friend"] = new() { [7] = loadout, [8] = [9] } };
}
