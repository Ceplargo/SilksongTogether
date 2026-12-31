using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SSMP.Game.Client.Save;
using Xunit;
using Slot = SSMP.Game.Client.Save.Loadout.Slot;
using Uses = SSMP.Game.Client.Save.Loadout.Uses;

namespace SSMP.Tests;

public class LoadoutTests {
    private static readonly Dictionary<string, List<Slot>> Crests = new() {
        ["Reaper"] = [new("Straight Pin", true), new("", true), new("", false)],
        ["Cloakless"] = []
    };
    private static readonly Dictionary<string, Slot> Floating = new() { ["Defend1"] = new("Flintstone", true) };
    private static readonly Dictionary<string, Uses> Left = new() { ["Straight Pin"] = new(2, 0, false), ["Flea Brew"] = new(0, 1, true) };
    private static readonly byte[] Whole = [.. Loadout.Encode(Crests, Floating), .. Loadout.EncodeUses(Left)];

    [Fact]
    public void A_loadout_reads_back_as_written() {
        var (crests, floating, uses) = Loadout.Decode(Whole);

        Assert.Equal(["Cloakless", "Reaper"], crests.Keys.OrderBy(k => k));
        Assert.Equal(Crests["Reaper"], crests["Reaper"]);
        Assert.Empty(crests["Cloakless"]);
        Assert.Equal(Floating, floating);
        Assert.Equal(Left, uses);
    }

    [Fact]
    public void A_loadout_from_before_has_no_uses() {
        var (crests, floating, uses) = Loadout.Decode(Loadout.Encode(Crests, Floating));

        Assert.Equal(Crests["Reaper"], crests["Reaper"]);
        Assert.Equal(Floating, floating);
        Assert.Empty(uses);
    }

    [Fact]
    public void A_0_7_3_game_reads_the_slots_of_ours_and_not_its_uses() {
        Assert.NotEmpty(Loadout.EncodeUses(Left));
        var (crests, floating) = Decode073(Whole);

        Assert.Equal(Crests["Reaper"], crests["Reaper"]);
        Assert.Equal(Floating, floating);
    }

    [Fact]
    public void A_used_tool_comes_back_used_and_one_not_kept_comes_full() {
        Assert.Equal(new Uses(2, 1, true), Loadout.Back(new Uses(2, 1, true), new Uses(12, 5, false)));
        Assert.Equal(new Uses(12, 5, false), Loadout.Back(null, new Uses(12, 5, false)));
    }

    [Fact]
    public void Uses_over_what_the_tool_holds_are_cut_to_that() =>
        Assert.Equal(new Uses(12, 5, false), Loadout.Back(new Uses(15, 9, false), new Uses(12, 5, false)));

    [Fact]
    public void The_same_loadout_in_another_order_is_the_same_bytes() {
        var turned = Crests.Reverse().ToDictionary(p => p.Key, p => p.Value);

        Assert.NotEmpty(Loadout.Encode(Crests, Floating));
        Assert.Equal(Loadout.Encode(Crests, Floating), Loadout.Encode(turned, Floating));
        Assert.Equal(Loadout.EncodeUses(Left), Loadout.EncodeUses(Left.Reverse().ToDictionary(p => p.Key, p => p.Value)));
    }

    [Fact]
    public void Bytes_it_did_not_write_throw() {
        var cut = Loadout.Encode(Crests, Floating).SkipLast(3).ToArray();

        Assert.ThrowsAny<IOException>(() => Loadout.Decode(cut));
        Assert.ThrowsAny<IOException>(() => Loadout.Decode(Whole.SkipLast(3).ToArray()));
        Assert.Throws<InvalidDataException>(() => Loadout.Decode([99, 0, 0]));
        Assert.ThrowsAny<IOException>(() => Loadout.Decode([]));
    }

    [Fact]
    public void Kept_slots_go_on_as_they_were() =>
        Assert.Equal(Crests["Reaper"], Loadout.Fit(Crests["Reaper"], Shut(3), (_, _) => true));

    [Fact]
    public void A_slot_another_player_opened_meanwhile_stays_open() =>
        Assert.Equal([new("Straight Pin", true), new("", true), new("", true)],
            Loadout.Fit(Crests["Reaper"], [new("", false), new("", false), new("", true)], (_, _) => true));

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

        Assert.Null(watch.Change(data, () => ([1], []), 0));
        watch.Joined(data, ([1], []));
        watch.Left();
        Assert.Null(watch.Change(data, () => ([], []), 9));
    }

    [Fact]
    public void The_menus_new_PlayerData_sends_nothing() {
        var watch = new LoadoutWatch();
        watch.Joined(new object(), ([1], []));

        Assert.Null(watch.Change(new object(), () => ([], []), 9));
    }

    [Fact]
    public void A_change_goes_out_once_and_an_emptied_loadout_is_one() {
        var (watch, data) = (new LoadoutWatch(), new object());
        watch.Joined(data, ([1], []));

        Assert.Null(watch.Change(data, () => ([1], []), 9));
        Assert.Equal([], watch.Change(data, () => ([], []), 9)!);
        Assert.Null(watch.Change(data, () => ([], []), 99));
    }

    [Fact]
    public void Uses_alone_go_out_every_two_seconds_and_the_last_ones_always() {
        var (watch, data) = (new LoadoutWatch(), new object());
        watch.Joined(data, ([1], [12]));

        Assert.Equal([1, 11], watch.Change(data, () => ([1], [11]), 10)!);
        Assert.Null(watch.Change(data, () => ([1], [10]), 10.2));
        Assert.Null(watch.Change(data, () => ([1], [9]), 11.9));
        Assert.Equal([1, 9], watch.Change(data, () => ([1], [9]), 12)!);
        Assert.Null(watch.Change(data, () => ([1], [9]), 20));
    }

    [Fact]
    public void Changed_slots_go_at_once_and_so_do_uses_in_the_pause_menu() {
        var (watch, data) = (new LoadoutWatch(), new object());
        watch.Joined(data, ([1], [12]));
        watch.Change(data, () => ([1], [11]), 10);

        Assert.Equal([2, 10], watch.Change(data, () => ([2], [10]), 10.2)!);
        Assert.Null(watch.Change(data, () => ([2], [9]), 10.4));
        Assert.Equal([2, 9], watch.Change(data, () => ([2], [9]), 10.4, paused: true)!);
    }

    // (0.7.4, NOTES 4207) the whole read made 40 KB of garbage a second with every tool: the mark says when it's needed
    [Fact]
    public void An_unchanged_mark_reads_nothing_and_a_changed_one_at_once() {
        var (watch, data, reads) = (new LoadoutWatch(), new object(), 0);
        (byte[], byte[]) now = ([1], []);
        byte[]? At(double time, long mark, bool paused = false) =>
            watch.Change(data, () => { reads++; return now; }, time, paused, () => mark);
        watch.Joined(data, now);

        Assert.Null(At(1, 7));
        Assert.Null(At(1.2, 7));
        Assert.Equal(1, reads);
        now = ([2], []);
        Assert.Equal([2], At(1.4, 8)!);
        Assert.Null(At(1.6, 8));
        Assert.Equal(2, reads);
        Assert.Null(At(1.8, 8, paused: true));  // a quit goes through the pause menu: read there, whatever the mark says
        Assert.Equal(3, reads);
        now = ([3], []);
        Assert.Null(At(11.7, 8));
        Assert.Equal([3], At(11.9, 8)!);  // and every ten seconds
    }

    [Fact]
    public void Uses_held_back_go_out_later_by_the_same_mark() {
        var (watch, data) = (new LoadoutWatch(), new object());
        watch.Joined(data, ([1], [12]));

        Assert.Equal([1, 11], watch.Change(data, () => ([1], [11]), 10, false, () => 1)!);
        Assert.Null(watch.Change(data, () => ([1], [10]), 10.2, false, () => 2));
        Assert.Equal([1, 10], watch.Change(data, () => ([1], [10]), 12, false, () => 2)!);
    }

    [Fact]
    public void A_new_join_forgets_the_mark() {
        var (watch, data) = (new LoadoutWatch(), new object());
        watch.Joined(data, ([1], []));
        Assert.Null(watch.Change(data, () => ([1], []), 1, false, () => 1));
        watch.Joined(data, ([2], []));
        Assert.Equal([1], watch.Change(data, () => ([1], []), 1.2, false, () => 1)!);
    }

    [Fact]
    public void Only_a_join_puts_a_loadout_on() {
        var (watch, data) = (new LoadoutWatch(), new object());
        watch.Joining();
        watch.Arrived([1, 12]);
        Assert.Equal([1, 12], watch.Kept!);
        watch.Joined(data, ([1], [12]));

        // a throw goes out, another follows, and the first one's comes back
        watch.Change(data, () => ([1], [11]), 10);
        watch.Arrived([1, 11]);
        Assert.Null(watch.Kept);
        Assert.Equal([1, 10], watch.Change(data, () => ([1], [10]), 12)!);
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

    /// <summary>Loadout.Decode as 0.7.3 has it (commit 403e8ee3).</summary>
    private static (Dictionary<string, List<Slot>> Crests, Dictionary<string, Slot> Floating) Decode073(byte[] data) {
        using var reader = new BinaryReader(new MemoryStream(data));
        if (reader.ReadByte() is var version && version != 1) {
            throw new InvalidDataException($"A loadout of version {version}");
        }

        return (ReadCrests(), ReadCrests().ToDictionary(p => p.Key, p => p.Value.Single()));

        Dictionary<string, List<Slot>> ReadCrests() {
            var entries = new Dictionary<string, List<Slot>>();
            for (var left = reader.ReadUInt16(); left > 0; left--) {
                var name = reader.ReadString();
                var slots = new List<Slot>();
                for (var count = reader.ReadByte(); count > 0; count--) {
                    slots.Add(new Slot(reader.ReadString(), reader.ReadBoolean()));
                }

                entries[name] = slots;
            }

            return entries;
        }
    }

    private static List<Slot> Shut(int count) => Enumerable.Repeat(new Slot("", false), count).ToList();

    private static Dictionary<string, Dictionary<ushort, byte[]>> Stores(byte[] loadout) =>
        new() { ["friend"] = new() { [7] = loadout, [8] = [9] } };
}
