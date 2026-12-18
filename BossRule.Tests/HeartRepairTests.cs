using Xunit;

namespace BossRule.Tests;

// (0.7 sounds B, NOTES 2154) a save from 0.6.0 that lost a Silk Heart: the flag set by the friend's return while its +1
// was skipped, and the leader's never came: silkRegenMax under the count of the hearts' win flags, given back at load
public class HeartRepairTests {
    [Theory]
    [InlineData(0, 1, 1)]  // the Bell Beast's flag, no heart: one given back
    [InlineData(1, 1, 0)]  // whole
    [InlineData(2, 1, 0)]  // more hearts than read flags (Lace's tower): never lowered
    [InlineData(0, 2, 2)]  // the Bell Beast's and the Ward boss's flags, no heart: both given back
    [InlineData(1, 2, 1)]  // both flags, one heart there: the other given back, 2
    [InlineData(2, 2, 0)]  // both flags, both hearts: whole
    [InlineData(0, 0, 0)]  // no flag: left alone
    [InlineData(1, 0, 0)]  // no flag, a heart had elsewhere: left alone
    public void Gives_back_only_up_to_the_count_of_the_read_flags(int value, int flags, int given) =>
        Assert.Equal(given, HeartRepair.ToRepair(value, flags));

    [Fact]  // only flags set after the heart (Bone_05's Battle End End, Ward_02's Battle End on HEART COLLECTED, Lace's
    // tower on the memory's return: the game-alone run, NOTES 2105), whose boss scene never loads again once set
    public void Reads_the_Bell_Beasts_the_Ward_bosss_and_Lace_s_tower_flags() =>
        Assert.Equal(new[] { "defeatedBellBeast", "wardBossDefeated", "defeatedLaceTower" }, HeartRepair.Flags);

    // (0.7 sounds B, NOTES 2109) a heart's memory with its flag already set as a game comes in: that game's add repeats a
    // heart the save has (a friend continued into it by its own respawn point)
    [Theory]
    [InlineData("Memory_Silk_Heart_BellBeast", "defeatedBellBeast", true)]   // its flag set: a repeat
    [InlineData("Memory_Silk_Heart_BellBeast", "", false)]                    // its flag false: a first run
    [InlineData("Memory_Silk_Heart_BellBeast", "wardBossDefeated", false)]    // another heart's flag only
    [InlineData("Memory_Silk_Heart_WardBoss", "wardBossDefeated", true)]
    [InlineData("Memory_Silk_Heart_LaceTower", "defeatedLaceTower", true)]
    [InlineData("Memory_Silk_Heart_SongGolem", "defeatedSongGolem", false)]   // the Fourth Chorus's: its flag comes first
    [InlineData("Bone_05", "defeatedBellBeast", false)]                       // no memory
    public void A_hearts_memory_with_its_flag_set_is_had(string scene, string set, bool had) =>
        Assert.Equal(had, HeartRepair.Had(scene, name => name == set));
}
