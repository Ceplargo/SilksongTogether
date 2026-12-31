using System.Collections.Generic;
using System.IO;
using System.Linq;
using SSMP.Game.Client.Save;
using SSMP.Game.Client.Save.Complex;
using SSMP.Game.Server.Save;
using Xunit;

namespace SSMP.Tests;

public class OpenSlotsTests {
    private static readonly ComplexFieldSpec Crests = ComplexFieldSpecs.All[OpenSlots.Crests];
    private static readonly ComplexFieldSpec Items = ComplexFieldSpecs.All["Collectables"];

    // slots 2 and 3 of every crest open with a locket
    private const int Slot2 = 1 << 2, Slot3 = 1 << 3;

    private static int Locked(string crest) => Slot2 | Slot3;

    private static string Family(string crest) => crest.Split('_')[0];

    private static Projection Crest(string name, int open, int owned = 1) =>
        new() { [name] = new() { ["IsUnlocked"] = owned, [OpenSlots.Member] = open } };

    /// <summary>The server's store and claims, and each player's game, as ServerManager and SaveManager use them.</summary>
    private class Group {
        private readonly ActionClaims _claims = new();
        private byte[] _crests;
        private byte[] _items;
        public double Now;

        public Group(int lockets) {
            _crests = ProjectionOps.Encode(true, ProjectionOps.Snapshot(Crest("Reaper", 0)));
            _items = ProjectionOps.Encode(true, [new EntryChange(OpenSlots.Locket, "Amount", lockets)]);
        }

        /// <summary>A player whose game shows this slot shut opens it with a locket.</summary>
        public void Opens(string player, int slot) {
            var marker = OpenSlots.Paid(Crest("Reaper", 0), Crest("Reaper", slot), Locked, Family);
            if (marker.Length > 0 && !_claims.Claim(marker, player, Now)) return;
            _crests = Merge(_crests, Crests, new EntryChange("Reaper", OpenSlots.Member, slot));
            _items = Merge(_items, Items, new EntryChange(OpenSlots.Locket, "Amount", -1));
        }

        public int Open => ProjectionOps.Decode(_crests).Changes.Single(c => c.Member == OpenSlots.Member).Value;
        public int Lockets => ProjectionOps.Decode(_items).Changes.Single(c => c.Entry == OpenSlots.Locket).Value;

        private static byte[] Merge(byte[] store, ComplexFieldSpec spec, EntryChange change) =>
            ProjectionOps.MergeIntoSnapshot(store, ProjectionOps.Encode(false, [change]), spec);
    }

    [Fact]
    public void Two_players_slots_join() {
        var group = new Group(2);
        group.Opens("host", Slot2);
        group.Opens("friend", Slot3);
        Assert.Equal((Slot2 | Slot3, 0), (group.Open, group.Lockets));
    }

    [Fact]
    public void A_slot_never_closes() {
        foreach (var whole in new[] { true, false }) {
            var now = Crest("Reaper", Slot2);
            ProjectionOps.Apply(now, [new EntryChange("Reaper", OpenSlots.Member, 0)], Crests, whole);
            Assert.Equal(Slot2, now["Reaper"][OpenSlots.Member]);
        }
    }

    [Fact]
    public void A_slot_of_a_crest_this_player_has_not_got_is_kept_for_it() {
        var now = Crest("Reaper", 0, owned: 0);
        ProjectionOps.Apply(now, [new EntryChange("Reaper", OpenSlots.Member, Slot2)], Crests, false);
        ProjectionOps.Apply(now, [new EntryChange("Reaper", "IsUnlocked", 1)], Crests, false);
        Assert.Equal((1, Slot2), (now["Reaper"]["IsUnlocked"], now["Reaper"][OpenSlots.Member]));
    }

    [Fact]
    public void The_same_slot_opened_by_two_gives_one_locket_back() {
        var group = new Group(2);
        group.Opens("host", Slot2);
        group.Opens("friend", Slot2);
        Assert.Equal((Slot2, 1), (group.Open, group.Lockets));
    }

    [Fact]
    public void The_same_slot_opened_by_two_with_one_locket_makes_none() {
        var group = new Group(1);
        group.Opens("host", Slot2);
        group.Opens("friend", Slot2);
        Assert.Equal((Slot2, 0), (group.Open, group.Lockets));
    }

    [Fact]
    public void A_locket_held_over_a_long_drop_comes_back_too() {
        // the friend's line drops, both open the slot, and its rejoin brings the held change more than a minute later
        var group = new Group(2);
        group.Opens("host", Slot2);
        group.Now = 10 * ActionClaims.KeepSeconds;
        group.Opens("friend", Slot2);
        Assert.Equal((Slot2, 1), (group.Open, group.Lockets));
    }

    [Fact]
    public void Two_slots_with_one_locket_stay_open_and_leave_none() {
        var group = new Group(1);
        group.Opens("host", Slot2);
        group.Opens("friend", Slot3);
        Assert.Equal((Slot2 | Slot3, 0), (group.Open, group.Lockets));
    }

    [Fact]
    public void Only_a_slot_opened_with_a_locket_is_paid_for() {
        Assert.NotEqual("", OpenSlots.Paid(Crest("Reaper", 1), Crest("Reaper", 1 | Slot2), Locked, Family));
        // a slot that is open by itself, the crest just got, and an upgrade that takes the slots over
        Assert.Equal("", OpenSlots.Paid(Crest("Reaper", 0), Crest("Reaper", 1), Locked, Family));
        Assert.Equal("", OpenSlots.Paid(Crest("Reaper", 0, owned: 0), Crest("Reaper", Slot2), Locked, Family));
        Assert.Equal("", OpenSlots.Paid(new Projection(), Crest("Hunter_v2", Slot2), Locked, Family));
        Assert.Equal("", OpenSlots.Paid(Crest("Reaper", Slot2), Crest("Reaper", Slot2), Locked, Family));
    }

    [Fact]
    public void A_slot_paid_for_in_two_versions_of_a_crest_is_one_slot() {
        var first = OpenSlots.Paid(Crest("Hunter", 0), Crest("Hunter", Slot2), Locked, Family);
        Assert.NotEqual("", first);
        Assert.Equal(first, OpenSlots.Paid(Crest("Hunter_v2", 0), Crest("Hunter_v2", Slot2), Locked, Family));
        Assert.NotEqual(first, OpenSlots.Paid(Crest("Hunter", 0), Crest("Hunter", Slot3), Locked, Family));
    }

    [Fact]
    public void Another_action_is_still_kept_for_a_minute_only() {
        var claims = new ActionClaims();
        Assert.True(claims.Claim("quest:Pilgrim Rags", "host", 0));
        Assert.True(claims.Claim("quest:Pilgrim Rags", "friend", ActionClaims.KeepSeconds));
    }

    [Fact]
    public void An_old_saves_slots_join_once_and_a_second_payment_comes_back() {
        var marks = new List<string> { "seen:visitedCitadel" };
        Dictionary<string, int>[] players = [
            new() { ["Reaper"] = Slot2, ["Hunter"] = Slot3 },
            new() { ["Reaper"] = Slot2 | Slot3 },
            new() { ["Reaper"] = Slot2, ["Beast"] = Slot2 }
        ];

        var joined = OpenSlots.JoinOnce(marks, players, Family);

        Assert.NotNull(joined);
        Assert.Equal(
            new Dictionary<string, int> { ["Reaper"] = Slot2 | Slot3, ["Hunter"] = Slot3, ["Beast"] = Slot2 },
            joined.Value.Open);
        Assert.Equal(2, joined.Value.Back); // Reaper's slot 2, paid for by three
        Assert.Contains("seen:visitedCitadel", marks);

        // the second start: by then everyone has them all, and nothing is given back again
        Assert.Null(OpenSlots.JoinOnce(marks, players.Select(_ => joined.Value.Open), Family));
    }

    [Fact]
    public void One_players_unreadable_slots_cost_only_that_player() {
        // three friends, each paid for a slot; the second's loadout can't be decoded
        int[] stored = [Slot2, -1, Slot2 | Slot3];
        var lost = 0;

        var players = OpenSlots.Readable(stored, slots => slots >= 0
            ? new Dictionary<string, int> { ["Reaper"] = slots }
            : throw new InvalidDataException("A loadout of version 9"), _ => lost++);
        var joined = OpenSlots.JoinOnce([], players, Family);

        Assert.Equal(1, lost);
        Assert.Equal(new Dictionary<string, int> { ["Reaper"] = Slot2 | Slot3 }, joined?.Open);
        Assert.Equal(1, joined?.Back);
    }

    [Fact]
    public void An_old_save_whose_reading_failed_is_joined_at_the_next_start() {
        var marks = new List<string>();
        var unread = new[] { Slot2 }.Select(Dictionary<string, int> (_) => throw new InvalidDataException());

        Assert.Throws<InvalidDataException>(() => OpenSlots.JoinOnce(marks, unread, Family));

        Assert.Equal(Slot2, OpenSlots.JoinOnce(marks, [new Dictionary<string, int> { ["Reaper"] = Slot2 }], Family)?.Open["Reaper"]);
    }

    [Fact]
    public void An_upgraded_crest_in_an_old_save_counts_as_one_payment() {
        // each paid once in the first version; the upgrade copied the slots
        Dictionary<string, int> host = new() { ["Hunter"] = Slot2, ["Hunter_v2"] = Slot2 }, friend = new(host);

        var joined = OpenSlots.JoinOnce([], [host, friend], Family);

        Assert.Equal(1, joined?.Back);
        Assert.Equal(new Dictionary<string, int> { ["Hunter"] = Slot2 }, joined?.Open);
    }

    [Fact]
    public void An_old_save_with_no_slot_open_is_done_too() {
        var marks = new List<string>();
        Assert.Equal(0, OpenSlots.JoinOnce(marks, [new Dictionary<string, int>()], Family)?.Back);
        Assert.Null(OpenSlots.JoinOnce(marks, [new Dictionary<string, int> { ["Reaper"] = Slot2 }], Family));
    }
}
