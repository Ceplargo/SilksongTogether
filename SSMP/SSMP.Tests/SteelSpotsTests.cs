using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Save;
using SSMP.Game.Client.Save.Complex;
using Xunit;

namespace SSMP.Tests;

// (0.7.4) The wish Steel Sentinel's three rooms: the host's for everyone, a find counts for all, once.
public class SteelSpotsTests {
    private static readonly ComplexFieldSpec Spec = ComplexFieldSpecs.All.GetValueOrDefault(SteelSpots.FieldName)
        ?? new ComplexFieldSpec(SteelSpots.FieldName, new Dictionary<string, MergeRule>());

    private static readonly (string, bool)[] Hosts = [("Shellwood_26", false), ("Hang_08", true), ("Aspid_01", false)];
    private static readonly (string, bool)[] Friends = [("Bone_East_14", false), ("Hang_08", false), ("Coral_28", true)];

    private static byte[] Stored((string Room, bool Seen)[] rooms) {
        var projection = new Projection();
        foreach (var (room, seen) in rooms) projection[room] = new Dictionary<string, int> { ["IsSeen"] = seen ? 1 : 0 };
        return ProjectionOps.Encode(true, ProjectionOps.Snapshot(projection));
    }

    private static List<(string Room, bool Seen)> Joins((string, bool)[] own, byte[] stored) {
        var (snapshot, changes) = ProjectionOps.Decode(stored);
        return SteelSpots.Arrive(own, snapshot, changes);
    }

    private static IEnumerable<(string, bool)> Sorted(IEnumerable<(string, bool)> rooms) => rooms.OrderBy(r => r.Item1, StringComparer.Ordinal);

    [Fact]
    public void A_joining_friend_gets_the_hosts_three_with_what_is_found() =>
        Assert.Equal(Sorted(Hosts), Sorted(Joins(Friends, Stored(Hosts))));

    [Fact]
    public void A_friend_with_no_rooms_yet_gets_them() => Assert.Equal(Sorted(Hosts), Sorted(Joins([], Stored(Hosts))));

    [Fact]
    public void A_list_that_is_not_three_rooms_changes_nothing() {
        Assert.Equal(Friends, Joins(Friends, Stored([])));
        Assert.Equal(Friends, Joins(Friends, Stored(Hosts[..2])));
    }

    [Fact]
    public void A_find_marks_its_room_alone() =>
        Assert.Equal([("Shellwood_26", true), ("Hang_08", true), ("Aspid_01", false)],
            SteelSpots.Arrive(Hosts, false, [new EntryChange("Shellwood_26", "IsSeen", 1)]));

    [Fact]
    public void A_find_in_a_room_this_game_has_not_adds_no_room() =>
        Assert.Equal(Hosts, SteelSpots.Arrive(Hosts, false, [new EntryChange("Coral_28", "IsSeen", 1)]));

    [Fact]
    public void Two_players_finds_are_both_kept_and_the_same_one_counts_once() {
        var stored = Stored(Hosts);
        foreach (var room in new[] { "Shellwood_26", "Aspid_01", "Shellwood_26" }) {
            stored = ProjectionOps.MergeIntoSnapshot(stored, ProjectionOps.Encode(false, [new EntryChange(room, "IsSeen", 1)]), Spec);
        }

        var rejoined = Joins(Hosts, stored);
        Assert.Equal(3, rejoined.Count);
        Assert.All(rejoined, room => Assert.True(room.Seen, room.Room));
    }

    [Fact]
    public void The_rooms_are_sent_as_an_item_container_and_shared() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        var entry = json.RootElement.GetProperty("playerData").GetProperty(SteelSpots.FieldName);
        Assert.True(entry.GetProperty("Sync").GetBoolean());
        Assert.Equal("System.Byte[]", entry.GetProperty("VarType").GetString());
        Assert.True(entry.GetProperty("Additive").GetBoolean());
        Assert.Equal("Shared", entry.GetProperty("Kind").GetString());
        Assert.False(entry.TryGetProperty("AfterRelease072", out _)); // its number is where every version has it
    }
}
