using System.IO;
using System.Linq;
using BossRule;
using Xunit;

namespace BossRule.Tests;

public class TripRuleTests {
    // the row back rows the boat with that game's hero on it: a friend's hero stands somewhere else
    [Theory]
    [InlineData("Return Call", "Fade Down")]
    [InlineData("Fade Down", "Fade Down")]
    [InlineData("Fade Down First Blue Travel", "Fade Down First Blue Travel")]
    [InlineData("Fade Start", "Fade Start")]
    public void A_friend_leaves_by_the_state_that_moves_no_hero(string told, string own) =>
        Assert.Equal(own, TripRule.OwnState(told));

    [Fact]
    public void The_boat_lands_at_the_town_by_its_own_door() {
        Assert.Equal("door_arriveAtBay", TripRule.BoatDoor("Bay_01"));
        Assert.Equal("door_arriveByBoat", TripRule.BoatDoor("Bay_Fort_01"));
    }

    [Fact]
    public void The_boats_and_the_submersible_are_trips_with_one_choice() {
        var trips = CutsceneCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "cutscenes.json")))
            .Where(e => e.Trip).ToList();

        Assert.Equal(new[] { "bay_boat", "bay_boat_town", "bay_submersible" }, trips.Select(e => e.Name));
        Assert.All(trips, e => Assert.True(e is { OneChoice: true, Follow: true, KeepsHero: false }));
        Assert.Equal(new[] { "Fade Start" }, trips[2].Start);
    }
}
