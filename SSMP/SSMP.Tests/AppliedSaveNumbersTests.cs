using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Save;
using SSMP.Game.Client.Save.Complex;
using SSMP.Game.Server.Save;
using Xunit;

namespace SSMP.Tests;

public class AppliedSaveNumbersTests {
    [Fact]
    public void A_new_number_is_applied() => Assert.True(new AppliedSaveNumbers().TryAdd(5));

    [Fact]
    public void A_number_seen_before_is_not_applied_again() {
        var applied = new AppliedSaveNumbers();
        applied.TryAdd(5);
        Assert.False(applied.TryAdd(5));
    }

    [Fact]
    public void Numbers_out_of_order_each_apply_once() {
        var applied = new AppliedSaveNumbers();
        Assert.True(applied.TryAdd(10));
        Assert.True(applied.TryAdd(8));
        Assert.True(applied.TryAdd(9));
        Assert.False(applied.TryAdd(8));
        Assert.False(applied.TryAdd(10));
    }

    [Fact]
    public void Only_the_last_4096_are_kept() {
        var applied = new AppliedSaveNumbers();
        applied.TryAdd(1);
        for (ulong n = 2; n <= 5001; n++) {
            applied.TryAdd(n);
        }

        // Number 1 is no longer kept: older than every kept number, it counts as applied long ago
        Assert.False(applied.TryAdd(1));
        Assert.True(applied.TryAdd(5002));
    }

    // 0.7.1 Looks' find: the first of two quick changes is lost, and sent again after the second
    [Fact]
    public void An_older_whole_value_sent_again_does_not_replace_the_newer_one() {
        var applied = new AppliedSaveNumbers();
        Assert.True(applied.TryAdd(101) && applied.TakesWhole(5, 101));
        Assert.True(applied.TryAdd(100)); // the server never had it: only the order tells
        Assert.False(applied.TakesWhole(5, 100));
        Assert.True(applied.TakesWhole(5, 102));
    }

    [Fact]
    public void Each_value_has_its_own_order() {
        var applied = new AppliedSaveNumbers();
        Assert.True(applied.TakesWhole(5, 101));
        Assert.True(applied.TakesWhole(6, 100));
        Assert.False(applied.TakesWhole(5, 99));
    }

    // the trap: a restarted game whose PC's clock was set back counts from a lower number
    [Fact]
    public void After_a_join_lower_numbers_are_taken_and_ordered_again() {
        var applied = new AppliedSaveNumbers();
        Assert.True(applied.TakesWhole(5, 101));
        applied.Joined();
        Assert.True(applied.TakesWhole(5, 11));
        Assert.False(applied.TakesWhole(5, 10));
        Assert.True(applied.TakesWhole(5, 12));
    }

    // the project's question: a change held over a drop, against the comparison the rejoin clears. Its number is
    // from before the join; it comes with the join only, once or again when that join fails
    [Fact]
    public void A_change_held_over_a_drop_is_stored_once_and_never_over_a_later_one() {
        var held = new HeldSaveUpdates();
        held.Connected(1);
        var server = new AppliedSaveNumbers();
        byte[] stored = [];
        void Arrives(ulong number, byte[] value) {
            if (server.TryAdd(number) && server.TakesWhole(5, number)) stored = value;
        }

        void Joins() {
            foreach (var update in held.ForRejoin()!.Value.Updates) Arrives(update.Number, update.Value);
            server.Joined();
        }

        Arrives(held.Add(5, [1], false, 0), [1]);
        held.Add(5, [2], false, 1); // lost with the connection, and the newest there is
        Joins();
        Assert.Equal([2], stored);

        stored = [9]; // to see whether the same held change is stored a second time
        Joins(); // the answer to that join was lost, so it comes again
        Assert.Equal([9], stored);

        Arrives(held.Add(5, [3], false, 2), [3]);
        Assert.Equal([3], stored);
        Arrives(held.Add(5, [4], false, 3), [4]);
        Joins();
        Assert.Equal([4], stored);
    }

    // Looks' second find: with item sharing off the item lists go out as new totals of the entries that changed, so each
    // entry has its own order. The spent locket's total, lost and sent again, brought the locket back beside its open slot
    [Fact]
    public void An_older_item_total_does_not_replace_a_newer_one_but_its_other_items_count() {
        var spec = ComplexFieldSpecs.All["Collectables"];
        var server = new AppliedSaveNumbers();
        byte[]? stored = null;
        void Arrives(ulong number, bool totals, params EntryChange[] changes) => stored = ProjectionOps.MergeIntoSnapshot(
            stored, ProjectionOps.Encode(totals, changes), spec, c => server.TakesWhole(5, number, $"{c.Entry}/{c.Member}")
        );
        Dictionary<string, int> Has() => ProjectionOps.Decode(stored!).Changes.ToDictionary(c => c.Entry, c => c.Value);

        Arrives(100, true, new EntryChange("Locket", "Amount", 2));
        Arrives(102, true, new EntryChange("Locket", "Amount", 0));
        Arrives(101, true, new EntryChange("Locket", "Amount", 1), new EntryChange("Shell", "Amount", 3));
        Assert.Equal(new Dictionary<string, int> { ["Locket"] = 0, ["Shell"] = 3 }, Has());

        Arrives(99, false, new EntryChange("Locket", "Amount", 4)); // a change to add counts whenever it comes
        Assert.Equal(4, Has()["Locket"]);
    }

    // 0.7.2: the same with item sharing on, where a quest's accepted and completed flags are the lists' only values sent whole
    [Fact]
    public void An_older_shared_flag_is_left_out_and_the_rest_of_its_update_stays() {
        var spec = ComplexFieldSpecs.All["QuestCompletionData"];
        var server = new AppliedSaveNumbers();
        List<EntryChange> Arrives(ulong number, params EntryChange[] changes) => ProjectionOps.Decode(ProjectionOps.WithoutOlder(
            ProjectionOps.Encode(false, changes), spec, c => server.TakesWhole(5, number, $"{c.Entry}/{c.Member}")
        )).Changes;
        EntryChange[] done = [new("Q", "IsAccepted", 0), new("Q", "IsCompleted", 1)];

        Assert.Equal(done, Arrives(102, done));
        EntryChange count = new("Q", "CompletedCount", 1), ever = new("Q", "WasEverCompleted", 1), other = new("R", "IsAccepted", 1);
        Assert.Equal([count, ever, other], Arrives(101, new("Q", "IsAccepted", 1), count, ever, other));
        Assert.Empty(Arrives(100, new EntryChange("Q", "IsAccepted", 1)));
    }

    // the same find, the line drop: which updates are all held for the rejoin, and which only the last of
    [Theory]
    [InlineData("Collectables", false, 2)] // item sharing off: new totals of what changed
    [InlineData("Collectables", true, 2)]
    [InlineData("Tools", false, 2)]
    [InlineData("geo", true, 2)]
    [InlineData("geo", false, 1)]
    [InlineData("ExtraToolEquips", false, 1)] // the loadout is always whole
    public void Item_lists_and_changes_to_add_are_all_held_and_whole_values_only_once(string name, bool delta, int count) {
        var held = new HeldSaveUpdates();
        held.Connected(1);
        held.Add(5, [1], SaveSyncRules.HoldsEvery(name, delta), 0);
        held.Add(5, [2], SaveSyncRules.HoldsEvery(name, delta), 1);
        Assert.Equal(count, held.ForRejoin()!.Value.Updates.Count);
    }
}
