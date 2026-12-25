using System.IO;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class FriendWayTests {
    private const string Rooms = "Town: Well Road\nWell: Town Deep\nRoad: Town Hut\nHut: Road Deep\nDeep: Well Hut\nMemory: Memory_End\n";

    private static (string, int)? Way(string to, params string[] visited) =>
        FriendWay.Next(FriendWay.Parse(Rooms), "Town", ["Well", "Road"], to, visited);

    [Fact]
    public void TheExitToTheNextRoomIsItsOwn() => Assert.Equal(("Road", 1), Way("Road"));

    [Fact]
    public void FurtherOnItIsTheShortestWaysFirstExit() => Assert.Equal(("Well", 2), Way("Deep"));

    [Fact]
    public void AWayThroughVisitedRoomsComesBeforeAShorterOne() => Assert.Equal(("Road", 3), Way("Deep", "Road", "Hut"));

    [Fact]
    public void AFriendsNewRoomNeedsNoVisit() => Assert.Equal(("Road", 2), Way("Hut", "Road"));

    [Fact]
    public void NoWayIsNone() => Assert.Null(Way("Memory_End"));

    [Fact]
    public void RoomNamesMeetInAnyCase() => Assert.Equal(("Well", 2), Way("deep"));

    [Fact]
    public void AnExitThisRoomHasShutIsNotTaken() =>
        Assert.Equal(("Road", 3), FriendWay.Next(FriendWay.Parse(Rooms), "Town", ["Road"], "Deep", []));

    [Fact]
    public void TheShippedTableLeadsOutOfTheFirstTown() {
        using var stream = typeof(FriendWayTests).Assembly.GetManifestResourceStream("doors.txt")!;
        var doors = FriendWay.Parse(new StreamReader(stream).ReadToEnd());
        Assert.NotNull(FriendWay.Next(doors, "Bonetown", doors["Bonetown"], "Belltown", []));
        Assert.DoesNotContain(doors, d => d.Value.Any(string.IsNullOrWhiteSpace));
    }

    /// <summary>Rooms a door names and the table has no line for. The search stops there, so each needs its reason.</summary>
    private static readonly string[] KnownEnds = [
        "Bay_04", "Bay_05", // the Sea of Sorrow's own rooms: 0.7.3
        "Belltown_Room_Fisher" // the game has no such room
    ];

    [Fact]
    public void EveryDoorLeadsToARoomWithItsOwnDoors() {
        using var stream = typeof(FriendWayTests).Assembly.GetManifestResourceStream("doors.txt")!;
        var doors = FriendWay.Parse(new StreamReader(stream).ReadToEnd());
        Assert.Equal(KnownEnds, doors.Values.SelectMany(to => to).Where(to => !doors.ContainsKey(to)).Distinct().OrderBy(to => to));
    }

    [Fact]
    public void AMarkerKeepsOffTheMasksAndOffAnother() {
        Assert.Equal((0.2f, 0.78f), FriendWay.Clear(0.2f, 0.93f, []));
        Assert.Equal((0.5f, 0.93f), FriendWay.Clear(0.5f, 0.93f, []));
        Assert.Equal((0.93f, 0.5f), FriendWay.Clear(0.93f, 0.5f, [(0.07f, 0.5f)]));
        Assert.Equal((0.93f, 0.38f), FriendWay.Clear(0.93f, 0.5f, [(0.93f, 0.5f)]));
        Assert.Equal((0.93f, 0.31f), FriendWay.Clear(0.93f, 0.07f, [(0.93f, 0.07f), (0.93f, 0.19f)]));
    }

    [Theory]
    [InlineData(0.5f, 0.7f, 0.5f, 0.7f, true)] // in view: at the place
    [InlineData(2.5f, 0.5f, 0.9f, 0.5f, false)] // far right: the right edge, level
    [InlineData(0.5f, -3f, 0.5f, 0.1f, false)]
    [InlineData(-1.5f, 1.5f, 0.1f, 0.7f, false)] // along the line from the middle
    public void AMarkerStandsAtThePlaceOrTheEdge(float x, float y, float atX, float atY, bool inView) {
        var (gotX, gotY, got) = FriendWay.Edge(x, y, 0.1f);
        Assert.Equal((atX, atY, inView), (System.MathF.Round(gotX, 3), System.MathF.Round(gotY, 3), got));
    }
}
