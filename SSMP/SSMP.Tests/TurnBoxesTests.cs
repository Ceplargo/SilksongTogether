using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

// (0.5 enemies A, NOTES 729) The Swamp Mosquito's Stab 2 turns it back to 0 as its Stab 1's Stab Collider goes off:
// the box's state goes out ahead of the replayed turn
public class TurnBoxesTests {
    [Fact]
    public void A_replayed_turn_of_an_entity_with_hurt_boxes_takes_their_state_first() =>
        Assert.True(TurnBoxes.SendsFirst(true, true));

    [Fact]
    public void Another_replayed_action_does_not() =>
        Assert.False(TurnBoxes.SendsFirst(false, true));

    [Fact]
    public void Nor_a_turn_of_an_entity_without_a_damage_component() =>
        Assert.False(TurnBoxes.SendsFirst(true, false));
}
