using System.Collections.Generic;
using SSMP.Game.Client.Save.Complex;
using Xunit;

namespace SSMP.Tests;

public class ProjectionOpsTests {
    private static readonly ComplexFieldSpec Tools = ComplexFieldSpecs.All["Tools"];
    private static readonly ComplexFieldSpec Collectables = ComplexFieldSpecs.All["Collectables"];

    private static Projection P(params (string Entry, string Member, int Value)[] values) {
        var projection = new Projection();
        foreach (var (entry, member, value) in values) {
            if (!projection.TryGetValue(entry, out var members)) {
                projection[entry] = members = new Dictionary<string, int>();
            }

            members[member] = value;
        }

        return projection;
    }

    private static EntryChange C(string entry, string member, int value) => new(entry, member, value);

    [Fact]
    public void Two_concurrent_add_deltas_both_count() {
        var target = P(("Simple Key", "Amount", 1));
        ProjectionOps.Apply(target, [C("Simple Key", "Amount", 1), C("Simple Key", "Amount", 1)], Collectables, snapshot: false);
        Assert.Equal(3, target["Simple Key"]["Amount"]);
    }

    [Fact]
    public void An_add_delta_never_takes_a_count_below_zero() {
        // Two players hand in one wish at once: each game takes its 12 rags, then the other's -12 arrives
        var target = P(("Pilgrim Rag", "Amount", 0));
        ProjectionOps.Apply(target, [C("Pilgrim Rag", "Amount", -12)], Collectables, snapshot: false);
        Assert.Equal(0, target["Pilgrim Rag"]["Amount"]);
    }

    [Fact]
    public void Max_never_lowers() {
        var target = P(("Straight Pin", "IsUnlocked", 1));
        ProjectionOps.Apply(target, [C("Straight Pin", "IsUnlocked", 0)], Tools, snapshot: false);
        Assert.Equal(1, target["Straight Pin"]["IsUnlocked"]);
    }

    [Fact]
    public void Diff_ignores_personal_members() =>
        Assert.Empty(ProjectionOps.Diff(P(("Straight Pin", "AmountLeft", 5)), P(("Straight Pin", "AmountLeft", 2)), Tools));

    // (0.7.4) a hand-in takes a tool by hiding it (ToolItem.Lock): the other player kept the Silk Snare after Soul Snare
    [Theory]
    [InlineData(0, 1)] // handed over
    [InlineData(1, 0)] // given back
    public void A_tool_handed_over_or_given_back_is_so_for_the_other_player(int was, int now) {
        var changes = ProjectionOps.Diff(
            P(("Silk Snare", "IsUnlocked", 1), ("Silk Snare", "IsHidden", was)),
            P(("Silk Snare", "IsUnlocked", 1), ("Silk Snare", "IsHidden", now)), Tools);
        var other = P(("Silk Snare", "IsUnlocked", 1), ("Silk Snare", "IsHidden", was), ("Extractor", "IsHidden", 0));
        ProjectionOps.Apply(other, changes, Tools, snapshot: false);
        Assert.Equal(now, other["Silk Snare"]["IsHidden"]);
        Assert.Equal(0, other["Extractor"]["IsHidden"]);
    }

    [Fact]
    public void A_stored_save_from_before_hides_no_tool() {
        var old = ProjectionOps.Encode(true, [C("Silk Snare", "IsUnlocked", 1), C("Straight Pin", "IsUnlocked", 1)]);
        var update = ProjectionOps.Encode(false, [C("Silk Snare", "IsHidden", 1)]);
        var joiner = new Projection();
        ProjectionOps.Apply(joiner, ProjectionOps.Decode(ProjectionOps.MergeIntoSnapshot(old, update, Tools)).Changes, Tools, snapshot: true);
        Assert.Equal(1, joiner["Silk Snare"].GetValueOrDefault("IsHidden"));
        Assert.Equal(0, joiner["Straight Pin"].GetValueOrDefault("IsHidden"));
    }

    [Fact]
    public void Tools_are_hidden_only_after_every_unlock() {
        // the unlock of a better tool puts it where the old one is worn: with the old one hidden first, the slot stayed empty
        var before = P(("Old", "IsUnlocked", 1), ("Same", "IsUnlocked", 1));
        var after = P(("Old", "IsUnlocked", 1), ("Same", "IsUnlocked", 1));
        after["Old"]["IsHidden"] = 1;
        after["Taken"] = new Dictionary<string, int> { ["IsHidden"] = 1, ["IsUnlocked"] = 1 }; // an unlock makes its entry new
        after["Upgrade"] = new Dictionary<string, int> { ["IsUnlocked"] = 1, ["IsHidden"] = 0 };
        Assert.Equal(
            [C("Taken", "IsUnlocked", 1), C("Upgrade", "IsUnlocked", 1), C("Old", "IsHidden", 1), C("Taken", "IsHidden", 1)],
            ProjectionOps.Writes(before, after)
        );
    }

    // (0.7.4) a refused kill goes back as its opposite: a kill sent after it, or another player's come meanwhile, stays
    [Fact]
    public void A_refused_kills_opposite_takes_back_that_kill_only() {
        var journal = ComplexFieldSpecs.All["EnemyJournalKillData"];
        var refused = ProjectionOps.Encode(false, [C("Pilgrim 01", "Kills", 1), C("Pilgrim 02", "Kills", 3)]);
        var mine = P(("Pilgrim 01", "Kills", 6), ("Pilgrim 02", "Kills", 3), ("Mossgrub", "Kills", 1));
        var (snapshot, changes) = ProjectionOps.Decode(ProjectionOps.Opposite(refused)!);
        Assert.False(snapshot);
        ProjectionOps.Apply(mine, changes, journal, snapshot);
        Assert.Equal((5, 0, 1), (mine["Pilgrim 01"]["Kills"], mine["Pilgrim 02"]["Kills"], mine["Mossgrub"]["Kills"]));
        Assert.Null(ProjectionOps.Opposite(ProjectionOps.Encode(true, [C("Pilgrim 01", "Kills", 6)]))); // new values have none
    }

    // (0.7.4) a refused take of an item that was used at once: the count is right in the end, and never under 0
    [Theory]
    [InlineData(new[] { 1, -1, 1, -1 })] // taken, used, the other player's take comes, this one's goes back
    [InlineData(new[] { 1, 1, -1, -1 })]
    public void A_refused_take_of_a_used_item_leaves_none(int[] steps) {
        var mine = P(("Simple Key", "Amount", 0));
        foreach (var step in steps) {
            ProjectionOps.Apply(mine, [C("Simple Key", "Amount", step)], Collectables, snapshot: false);
            Assert.True(mine["Simple Key"]["Amount"] >= 0);
        }

        Assert.Equal(0, mine["Simple Key"]["Amount"]);
        var back = ProjectionOps.Decode(ProjectionOps.Opposite(ProjectionOps.Encode(false, [C("Simple Key", "Amount", 1)]))!);
        ProjectionOps.Apply(mine, back.Changes, Collectables, back.Snapshot);
        Assert.Equal(0, mine["Simple Key"]["Amount"]);
    }

    [Fact]
    public void Add_diff_is_a_delta() =>
        Assert.Equal(
            [C("Simple Key", "Amount", 2)],
            ProjectionOps.Diff(P(("Simple Key", "Amount", 1)), P(("Simple Key", "Amount", 3)), Collectables)
        );

    [Fact]
    public void Snapshot_sets_add_members_absolutely() {
        var target = P(("Simple Key", "Amount", 4));
        ProjectionOps.Apply(target, [C("Simple Key", "Amount", 2)], Collectables, snapshot: true);
        Assert.Equal(2, target["Simple Key"]["Amount"]);
    }

    [Fact]
    public void Snapshot_keeps_the_max_rule_and_adds_new_entries() {
        var target = P(("Straight Pin", "IsUnlocked", 1));
        ProjectionOps.Apply(target, [C("Straight Pin", "IsUnlocked", 0), C("Tacks", "IsUnlocked", 1)], Tools, snapshot: true);
        Assert.Equal((1, 1), (target["Straight Pin"]["IsUnlocked"], target["Tacks"]["IsUnlocked"]));
    }

    [Fact]
    public void Snapshot_rebuilds_the_projection() {
        var original = P(("Simple Key", "Amount", 3), ("Simple Key", "AmountWhileHidden", 1), ("Tool Metal", "Amount", 2));
        var rebuilt = new Projection();
        ProjectionOps.Apply(rebuilt, ProjectionOps.Snapshot(original), Collectables, snapshot: true);
        Assert.Equal((3, 1, 2), (rebuilt["Simple Key"]["Amount"], rebuilt["Simple Key"]["AmountWhileHidden"], rebuilt["Tool Metal"]["Amount"]));
    }

    [Fact]
    public void Absolute_diff_gives_new_values() =>
        Assert.Equal(
            [C("Simple Key", "Amount", 3)],
            ProjectionOps.Diff(P(("Simple Key", "Amount", 1)), P(("Simple Key", "Amount", 3)), Collectables, absolute: true)
        );

    [Fact]
    public void Changes_merge_into_a_stored_snapshot() {
        var stored = ProjectionOps.Encode(true, [C("Simple Key", "Amount", 1)]);
        var update = ProjectionOps.Encode(false, [C("Simple Key", "Amount", 1), C("Simple Key", "Amount", 1)]);
        var (snap, changes) = ProjectionOps.Decode(ProjectionOps.MergeIntoSnapshot(stored, update, Collectables));
        Assert.True(snap);
        Assert.Contains(C("Simple Key", "Amount", 3), changes);
    }

    [Fact]
    public void An_absolute_update_replaces_add_members_in_a_stored_snapshot() {
        var stored = ProjectionOps.Encode(true, [C("Simple Key", "Amount", 5)]);
        var update = ProjectionOps.Encode(true, [C("Simple Key", "Amount", 2)]);
        var (_, changes) = ProjectionOps.Decode(ProjectionOps.MergeIntoSnapshot(stored, update, Collectables));
        Assert.Equal([C("Simple Key", "Amount", 2)], changes);
    }

    [Fact]
    public void Changes_merge_into_nothing_stored_yet() {
        var update = ProjectionOps.Encode(false, [C("Straight Pin", "IsUnlocked", 1)]);
        var (_, changes) = ProjectionOps.Decode(ProjectionOps.MergeIntoSnapshot(null, update, Tools));
        Assert.Equal([C("Straight Pin", "IsUnlocked", 1)], changes);
    }

    [Fact]
    public void Encode_round_trips() {
        EntryChange[] changes = [C("Straight Pin", "IsUnlocked", 1), C("Simple Key", "Amount", -1)];
        var (snap, back) = ProjectionOps.Decode(ProjectionOps.Encode(false, changes));
        Assert.False(snap);
        Assert.Equal(changes, back);
    }
}
