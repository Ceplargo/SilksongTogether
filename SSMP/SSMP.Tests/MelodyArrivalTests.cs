using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class MelodyArrivalTests {
    // Cog_09: the host played the Architect's melody and its scaffold went; the friend's puzzle stayed in Wait For Notify
    // with its scaffold up and solid until the friend left and came back (probe_melody_scenes, both doers, NOTES 925)
    [Theory]
    [InlineData(true, "HasMelodyArchitect", "puzzle cylinders", "Cylinder States", "Wait For Notify", true)]
    [InlineData(true, "HasMelodyArchitect", "puzzle cylinders", "Cylinder States", "Has Melody Idle", false)]
    [InlineData(true, "HasMelodyArchitect", "puzzle cylinders", "Cylinder States", "Needolin Prompt", false)]
    [InlineData(true, "HasMelodyArchitect", "puzzle cylinders", "Cylinder States", null, false)]
    [InlineData(true, "HasMelodyArchitect", "puzzle cylinders", "Other", "Wait For Notify", false)]
    [InlineData(true, "HasMelodyArchitect", "another puzzle", "Cylinder States", "Wait For Notify", false)]
    [InlineData(true, "HasMelodyConductor", "puzzle cylinders", "Cylinder States", "Wait For Notify", false)]
    [InlineData(false, "HasMelodyArchitect", "puzzle cylinders", "Cylinder States", "Wait For Notify", false)]
    public void The_architects_melody_had_elsewhere_clears_this_scaffold_once(bool value, string name,
        string objectName, string fsm, string? state, bool cancels) {
        Assert.Equal(cancels, MelodyArrival.Cancels(value, name, objectName, fsm, state));
    }
}
