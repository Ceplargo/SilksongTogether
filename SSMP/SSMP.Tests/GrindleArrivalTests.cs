using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class GrindleArrivalTests {
    // Song_17: the host came upon Grindle, who emptied the chest there; the friend's Grindle kept waiting, and the host's
    // copied hit opened the chest the normal way in the friend's game (probe_song17_chest, NOTES 699)
    [Theory]
    [InlineData(true, "grindleChestEncountered", "Grindle Chest Thief", "Control", "Wait for Approach", true)]
    [InlineData(true, "grindleChestEncountered", "Grindle Chest Thief", "Control", "Rummaging", false)]
    [InlineData(true, "grindleChestEncountered", "Grindle Chest Thief", "Control", "Already Opened", false)]
    [InlineData(true, "grindleChestEncountered", "Grindle Chest Thief", "Control", null, false)]
    [InlineData(true, "grindleChestEncountered", "Grindle Chest Thief", "Other", "Wait for Approach", false)]
    [InlineData(true, "grindleChestEncountered", "Another NPC", "Control", "Wait for Approach", false)]
    [InlineData(true, "UnlockedBoneforestEastStation", "Grindle Chest Thief", "Control", "Wait for Approach", false)]
    [InlineData(false, "grindleChestEncountered", "Grindle Chest Thief", "Control", "Wait for Approach", false)]
    public void Grindle_met_elsewhere_rummages_here_once(bool value, string name, string objectName, string fsm,
        string? state, bool plays) {
        Assert.Equal(plays, GrindleArrival.Plays(value, name, objectName, fsm, state));
    }
}
