using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class TollArrivalTests {
    // Bellway_03: the host paid the toll, and the friend's game only set the value: its machine stayed in Inert and its
    // floor gate shut, as Unlock Behaviour reads the value only as the room loads (probe_bellway_gate, NOTES 619)
    [Theory]
    [InlineData(true, "UnlockedBoneforestEastStation", "Inert", true)]
    [InlineData(true, "UnlockedBoneforestEastStation", "Map Up", false)]
    [InlineData(true, "UnlockedBoneforestEastStation", "Prompt", false)]
    [InlineData(true, "UnlockedBoneforestEastStation", "Sequence Animation", false)]
    [InlineData(true, "UnlockedBoneforestEastStation", null, false)]
    [InlineData(true, "AnotherStationValue", "Inert", false)]
    [InlineData(false, "UnlockedBoneforestEastStation", "Inert", false)]
    public void A_toll_paid_elsewhere_opens_this_station_once(bool value, string machineValue, string? state,
        bool plays) {
        Assert.Equal(plays, TollArrival.Plays(value, "UnlockedBoneforestEastStation", machineValue, state));
    }

    // (0.5 World B, 5b) Arborium_Tube: the host paid the tube's toll, and the friend's machine stayed out (Inert) with
    // its tube locked; a tube's machine names its value "Unlocked PD Bool" and plays on from After Retract Pause
    [Theory]
    [InlineData("Pickup PlayerData Bool", "Sequence Animation")]
    [InlineData("Unlocked PD Bool", "After Retract Pause")]
    [InlineData("Another Variable", null)]
    public void Each_toll_machine_kind_plays_its_paid_sequence_from_its_own_state(string variable, string? start) {
        Assert.Equal(start, TollArrival.StartOf(variable));
        Assert.Equal(start != null, System.Array.IndexOf(TollArrival.Variables, variable) >= 0);
    }
}
