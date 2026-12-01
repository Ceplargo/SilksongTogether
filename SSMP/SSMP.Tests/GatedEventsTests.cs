using SSMP.Game.Client.Entity.Action;
using Xunit;

// (0.5 enemies A, NOTES 729) The Swamp Shaman's Summon sends TRAP through a SendEventByNameV3 gated by "Summon Trap":
// the other games' copies get it when the scene host's action sent it, and not when its bool kept it back
public class GatedEventsTests {
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)] // no bool set: the game's OnEnter sends nothing
    public void A_gated_event_goes_on_only_when_it_was_sent(bool active, bool none, bool sends) =>
        Assert.Equal(sends, GatedEvents.Sends(active, none));
}
