using System.Collections.Generic;
using SSMP.Game.Server.Save;
using Xunit;

namespace SSMP.Tests;

public class ModSaveLifecycleTests {
    [Fact]
    public void Old_mod_save_with_a_brand_new_game_is_archived() => Assert.True(ModSaveLifecycle.ShouldArchive(null, 12f));

    [Fact]
    public void Mod_save_of_a_running_game_is_kept() => Assert.False(ModSaveLifecycle.ShouldArchive(null, 4000f));

    [Fact]
    public void Mod_save_of_an_earlier_game_with_more_play_time_is_archived() =>
        Assert.True(ModSaveLifecycle.ShouldArchive(7200f, 300f));

    [Fact]
    public void Mod_save_written_with_this_save_is_kept() => Assert.False(ModSaveLifecycle.ShouldArchive(300f, 299.6f));

    // The game writes its slot after the mod save is written; a crash or a failed write in between leaves the slot
    // one autosave (3 minutes) behind the mod save
    [Fact]
    public void Mod_save_one_autosave_ahead_of_its_slot_is_kept() =>
        Assert.False(ModSaveLifecycle.ShouldArchive(3180f, 3000f));

    // (0.7.4) a Steel Soul run over before 10 minutes of play left its list of the dead for the next save in the slot,
    // which was marked dead with it (found by reading, 2026-12-29)
    [Fact]
    public void A_new_game_in_the_slot_sets_its_mod_save_aside() {
        var folder = System.IO.Directory.CreateTempSubdirectory();
        try {
            var path = System.IO.Path.Combine(folder.FullName, "user1.modsav");
            Assert.Null(ModSaveLifecycle.SetAside(path, "old", new System.DateTime(2026, 12, 29)));  // none there: nothing to do
            System.IO.File.WriteAllText(path, "the old run");
            var kept = ModSaveLifecycle.SetAside(path, "old", new System.DateTime(2026, 12, 29));
            Assert.False(System.IO.File.Exists(path));
            Assert.Equal("the old run", System.IO.File.ReadAllText(kept!));
        } finally {
            folder.Delete(true);
        }
    }

    // (0.7.4) a new game started without the mod moves nothing aside: the draws the game makes once per save tell them apart
    [Fact]
    public void A_mod_save_with_another_saves_draws_is_another_saves() {
        var own = ModSaveLifecycle.Draws([2, 1, 3], [3, 1, 2], ["Hang_08", "Aspid_01", "Coral_28"]);
        Assert.True(ModSaveLifecycle.SameSave(own, ModSaveLifecycle.Draws([2, 1, 3], [3, 1, 2], ["Aspid_01", "Coral_28", "Hang_08"])));
        Assert.False(ModSaveLifecycle.SameSave(own, ModSaveLifecycle.Draws([1, 2, 3], [3, 1, 2], ["Hang_08", "Aspid_01", "Coral_28"])));
        Assert.False(ModSaveLifecycle.SameSave(own, ModSaveLifecycle.Draws([2, 1, 3], [3, 1, 2], ["Hang_08", "Aspid_01", "Shellwood_26"])));
    }

    [Fact]
    public void A_mod_save_or_a_save_with_no_draws_on_record_is_kept() {
        var own = ModSaveLifecycle.Draws([2, 1, 3], [3, 1, 2], ["Hang_08", "Aspid_01", "Coral_28"]);
        Assert.True(ModSaveLifecycle.SameSave(null, own));  // written before 0.7.4
        Assert.Null(ModSaveLifecycle.Draws([], [3, 1, 2], ["Hang_08", "Aspid_01", "Coral_28"]));  // not drawn yet
        Assert.Null(ModSaveLifecycle.Draws(null, [3, 1, 2], null));
        Assert.True(ModSaveLifecycle.SameSave(own, null));
    }

    // The mod save is written before the slot: a crash between the two, at the first save with draws, has them drawn anew,
    // and the save's own mod save would be another's
    [Fact]
    public void Draws_are_recorded_only_once_the_slot_has_them() {
        Assert.Null(ModSaveLifecycle.Recorded("own", inSlot: null, before: null));
        Assert.Null(ModSaveLifecycle.Recorded("own", inSlot: "the game before", before: null));
        Assert.Equal("own", ModSaveLifecycle.Recorded("own", inSlot: "own", before: null));
        Assert.Equal("own", ModSaveLifecycle.Recorded("own", inSlot: null, before: "own"));  // no save yet since it was loaded
        Assert.Null(ModSaveLifecycle.Recorded(null, null, null));
    }

    // Setting a mod save aside takes the friends' progress with it: the save's own must stay, however it was opened last
    [Fact]
    public void The_same_save_keeps_its_mod_save() {
        const string own = "2,1,3|3,1,2|Aspid_01,Coral_28,Hang_08";
        Assert.False(ModSaveLifecycle.Anothers(own, own, 3180f, 3000f));  // after a crash: one autosave behind
        Assert.False(ModSaveLifecycle.Anothers(null, own, 3180f, 3000f));  // the same, before the draws were recorded
        Assert.False(ModSaveLifecycle.Anothers(own, own, 3000f, 90000f));  // played on alone without the mod
        Assert.False(ModSaveLifecycle.Anothers(own, own, 90000f, 3000f));  // a much older backup or restore point put back, whoever has died since
        Assert.False(ModSaveLifecycle.Anothers(own, null, 300f, 300f));
    }

    [Fact]
    public void Another_save_in_the_slot_does_not() {
        const string own = "2,1,3|3,1,2|Aspid_01,Coral_28,Hang_08";
        Assert.True(ModSaveLifecycle.Anothers("1,2,3|3,1,2|Aspid_01,Coral_28,Hang_08", own, 300f, 300f));
        Assert.True(ModSaveLifecycle.Anothers(null, own, 90000f, 3000f));  // by its time alone, as before 0.7.4
        Assert.True(ModSaveLifecycle.Anothers(own, null, 90000f, 3000f));
    }

    [Fact]
    public void Archive_name_does_not_collide_with_an_earlier_archive() {
        var now = new System.DateTime(2026, 10, 25, 4, 30, 15);
        var taken = new HashSet<string> { "user1.modsav.old-20261025043015" };
        Assert.Equal("user1.modsav.old-20261025043015-2", ModSaveLifecycle.ArchivePath("user1.modsav", "old", now, taken.Contains));
    }

    [Fact]
    public void Host_save_wins_over_the_mod_save_and_world_objects_stay() {
        var host = new Dictionary<ushort, byte[]> { [1] = [1] };
        var modSave = new Dictionary<ushort, byte[]> { [1] = [2], [9] = [3] };
        var merged = ModSaveLifecycle.MergeGlobalSaveData(host, modSave, _ => false);
        Assert.Equal([1], merged[1]);
        Assert.Equal([3], merged[9]);
        Assert.Equal(2, merged.Count);
    }

    [Fact]
    public void Changing_a_locked_setting_is_refused() =>
        Assert.Equal(
            "Item sharing is fixed for this save (on). For a new save, change ItemSharing in ssmp\\modsettings.json "
            + "before hosting.",
            ModSaveLifecycle.LockRefusal(true, true, false)
        );

    [Fact]
    public void Unlocked_setting_may_change() => Assert.Null(ModSaveLifecycle.LockRefusal(false, true, false));
}
