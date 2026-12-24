using System.IO;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.1 World, NOTES 2808) a Silk Heart's win is saved only as its memory ends: a player who walked out of Ward_02 and in
// again while the other was in that memory met the Ward boss again, alone (probe_heart_both "again", both orders)
public class HeartsOnTests {
    private const ushort Host = 0, Friend = 1;
    private static HeartsOn Hearts() => new(CutsceneCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "cutscenes.json"))));

    [Theory]
    [InlineData("silk_heart_bellbeast", "Bone_05", "Memory_Silk_Heart_BellBeast")]
    [InlineData("silk_heart_wardboss", "Ward_02", "Memory_Silk_Heart_WardBoss")]
    [InlineData("silk_heart_lacetower", "Song_Tower_01", "Memory_Silk_Heart_LaceTower")]
    public void A_hearts_room_is_held_from_its_touch_to_the_way_back(string name, string room, string memory) {
        var on = Hearts();
        Assert.True(on.Started(Host, name));
        Assert.Equal(room, on.Word);
        Assert.False(on.Entered(Host, memory));
        Assert.Equal(room, on.Word);
        Assert.True(on.Entered(Host, room));
        Assert.Equal("", on.Word);
    }

    // a save loaded inside the memory has no touch
    [Fact]
    public void A_player_who_continues_inside_the_memory_holds_it_too() {
        var on = Hearts();
        Assert.True(on.Entered(Friend, "Memory_Silk_Heart_WardBoss"));
        Assert.Equal("Ward_02", on.Word);
    }

    [Fact]
    public void The_room_is_held_until_the_last_of_two_is_out() {
        var on = Hearts();
        on.Started(Host, "silk_heart_wardboss");
        on.Entered(Friend, "Memory_Silk_Heart_WardBoss");
        Assert.False(on.Gone(Host));
        Assert.Equal("Ward_02", on.Word);
        Assert.True(on.Entered(Friend, "Ward_02"));
        Assert.Equal("", on.Word);
    }

    // lost inside: nobody is left to win it, so the fight is there again as in the game alone
    [Fact]
    public void A_player_gone_from_the_memory_lets_it_go() {
        var on = Hearts();
        on.Started(Host, "silk_heart_wardboss");
        Assert.True(on.Gone(Host));
        Assert.Equal("", on.Word);
    }

    // the host quit with both inside and hosted again, alone: player 1 never came back to let Bone_05 go
    [Fact]
    public void A_stopped_server_holds_nothing_for_the_next_session() {
        var on = Hearts();
        on.Started(Host, "silk_heart_bellbeast");
        on.Entered(Friend, "Memory_Silk_Heart_BellBeast");
        on.Clear();
        Assert.Equal("", on.Word);
        on.Entered(Host, "Bone_05");
        Assert.Equal("", on.Word);
    }

    [Fact]
    public void Another_cutscene_or_room_holds_nothing() {
        var on = Hearts();
        Assert.False(on.Started(Host, "silk_ending"));
        Assert.False(on.Entered(Host, "Ward_02"));
        Assert.Equal("", on.Word);
    }

    // its memory's own states are told too, from inside
    [Fact]
    public void Another_cutscenes_start_lets_nothing_go() {
        var on = Hearts();
        on.Started(Host, "silk_heart_wardboss");
        Assert.False(on.Started(Host, "silk_heart_wardboss/memory"));
        Assert.Equal("Ward_02", on.Word);
    }
}
