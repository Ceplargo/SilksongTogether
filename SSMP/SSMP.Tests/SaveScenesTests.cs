using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.6 world A) SaveScenes: a room's save watch takes its own scene's objects and its parts'.</summary>
public class SaveScenesTests {
    [Fact]
    public void A_scene_a_loader_adds_beside_the_room_is_watched_with_it() {
        // Aqueduct_05's caravan troupe (Caravan_States/Fleatopia loads Aqueduct_05_caravan) and Hang_04's boss scene
        Assert.True(SaveScenes.Watched("Aqueduct_05_caravan", "Aqueduct_05", null));
        Assert.True(SaveScenes.Watched("Aqueduct_05_festival", "Aqueduct_05", null));
        Assert.True(SaveScenes.Watched("Hang_04_boss", "Hang_04", "Hang_04"));
        Assert.True(SaveScenes.Watched("Aqueduct_05", "Aqueduct_05", null));
    }

    [Fact]
    public void Another_room_and_a_moves_target_are_not() {
        Assert.False(SaveScenes.Watched("Aqueduct_06", "Aqueduct_05", null));
        Assert.False(SaveScenes.Watched("Shellwood_11b_Memory", "Shellwood_11b", "Shellwood_11b_Memory"));
    }
}
