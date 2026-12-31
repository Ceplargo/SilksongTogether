using System;
using System.Collections.Generic;
using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class SaveSyncRulesTests {
    [Theory]
    [InlineData(SaveKind.Shared, false, false, true)]
    [InlineData(SaveKind.Personal, true, true, false)]
    [InlineData(SaveKind.Item, false, true, true)]
    [InlineData(SaveKind.Item, true, false, false)]
    public void Kind_decides_sharing(object kind, bool legacy, bool itemSharing, bool shared) =>
        Assert.Equal(shared, SaveSyncRules.IsShared((SaveKind) kind, legacy, itemSharing));

    // (0.6 test PC Task 3) the join's snapshot, applied at the main menu, looks into no room; a live arrival does, and
    // so does a snapshot applied with a game room loaded (the project's ruling: the skip can't hide a real arrival)
    // (0.7.1 sounds A, the join freeze) the join's snapshot puts away no loaded pickup, a room loaded or not: the save's
    // room loads next and its pickups read the values as they start. A live arrival still does
    [Fact]
    public void The_joins_snapshot_puts_away_no_pickup() {
        Assert.False(SaveSyncRules.PutsAwayPickups(joining: true, roomLoaded: true));
        Assert.False(SaveSyncRules.PutsAwayPickups(joining: true, roomLoaded: false));
        Assert.True(SaveSyncRules.PutsAwayPickups(joining: false, roomLoaded: true));
        Assert.True(SaveSyncRules.PutsAwayPickups(joining: false, roomLoaded: false));
    }

    // (0.7.1 sounds A, the join freeze) the snapshot's arrived deaths wait for one search at its end; a live one is kept
    // at once
    [Fact]
    public void The_joins_arrived_deaths_wait_for_one_search_at_its_end() {
        Assert.True(SaveSyncRules.WaitsForSnapshotEnd(joining: true));
        Assert.False(SaveSyncRules.WaitsForSnapshotEnd(joining: false));
    }

    [Fact]
    public void The_joins_snapshot_looks_into_no_room() {
        Assert.False(SaveSyncRules.LooksIntoRooms(joining: true, roomLoaded: false));
        Assert.True(SaveSyncRules.LooksIntoRooms(joining: true, roomLoaded: true));
        Assert.True(SaveSyncRules.LooksIntoRooms(joining: false, roomLoaded: false));
        Assert.True(SaveSyncRules.LooksIntoRooms(joining: false, roomLoaded: true));
    }

    // (0.7.1, NOTES 2861) Bone_07's Rock Roller, killed by the host: the friend's own was switched off before it read its
    // saved death, and leaving the room saved it alive. One never saved, or saved alive, stays as it is
    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(false, true, false, false)]
    [InlineData(null, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, false)]
    public void An_enemy_switched_off_keeps_its_saved_death(bool? saved, bool enemy, bool roll, bool keeps) =>
        Assert.Equal(keeps, SaveSyncRules.KeepsSavedDeath(saved, enemy, roll));

    // (0.7, known-differences rows 91 and 107) Aqueduct_07's map inspect: no PlayerData bool, no saved item, its item the
    // Aqueduct Map. After the friend read it, the host's game got HasAqueductMap but kept the inspect until the room loaded
    // Not the pickup this player is taking (NOTES 2344): from 0.75 s into its routine the item can't be got again, and
    // putting it away there would end the routine before the hero got control back; nor one this player took here
    [Theory]
    // (NOTES 4074) nor one whose own saved item is shared; the Lodestone's and the Grey Memento's aren't (persistent, not
    // listed): it lay there still for the other player once one had it
    [InlineData("", false, false, true, false, false, true)]
    [InlineData(null, false, false, true, false, false, true)]
    [InlineData("", false, false, true, true, false, false)]
    [InlineData("", false, false, false, false, false, false)]
    [InlineData("", true, true, true, false, false, false)]
    [InlineData("", true, false, true, false, false, true)]
    [InlineData("", true, false, true, true, false, false)]
    [InlineData("", true, false, true, false, true, false)]
    [InlineData("broodMotherEyeCollected", false, false, true, false, false, false)]
    [InlineData("", false, false, true, false, true, false)]
    public void A_pickup_whose_item_cant_be_got_again_goes_away(string? playerDataBool, bool persistent, bool listed,
        bool item, bool canGetMore, bool taking, bool goes) {
        Assert.Equal(goes, SaveSyncRules.PutsAwayByItem(playerDataBool, persistent, listed, item, canGetMore, taking));
    }

    // (NOTES 4074) an item a player can hold several of can still be got: one taken, the other of its kind in the room stays
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_of_two_of_a_kind_taken_leaves_the_other(bool persistent) =>
        Assert.False(SaveSyncRules.PutsAwayByItem("", persistent, listed: false, item: true, canGetMore: true, taking: false));

    [Fact]
    public void No_kind_falls_back_to_legacy() => Assert.True(SaveSyncRules.IsShared(null, true, false));

    // (0.7.3) a join accepted while playing: the friend's part of a 0.7.2 mod save has no value of the bay's, so the
    // friend's own save's would stay; those start over, the loadout by its own rule
    [Fact]
    public void Values_the_join_leaves_out_start_over() => Assert.Equal(
        ["TavernDiceGameBank", "BoatbugGameScore"],
        SaveSyncRules.LeftOut(["geo", "TavernDiceGameBank", Loadout.FieldName, "BoatbugGameScore"], name => name == "geo"));

    // (0.7.3) the compiled checks are of fields that never change: the first join makes them, a later one keeps them
    [Theory]
    [InlineData(0, 1295, true)]
    [InlineData(1295, 1295, false)]
    public void The_field_checks_are_compiled_once(int made, int fields, bool compiles) =>
        Assert.Equal(compiles, SaveSyncRules.CompilesChecks(made, fields));

    // (0.3.22) A join's save with one value that throws on apply: the values after it still land, and it is reported
    [Fact]
    public void One_bad_value_does_not_stop_the_rest() {
        var values = new Dictionary<ushort, byte[]> { [1] = new byte[] { 1 }, [2] = new byte[] { 2 }, [3] = new byte[] { 3 } };
        var applied = new List<ushort>();
        var skipped = new List<ushort>();
        SaveSyncRules.ApplyEach(values, (index, _) => {
            if (index == 2) throw new InvalidCastException("bad value");
            applied.Add(index);
        }, (index, _) => skipped.Add(index));
        Assert.Equal(new ushort[] { 1, 3 }, applied);
        Assert.Equal(new ushort[] { 2 }, skipped);
    }
}
