using System.Linq;
using Xunit;
using Box = BossRule.WayIn.Box;

namespace BossRule.Tests;

// (0.7.3, 2026-12-26: no arena can be walked past) the gate the hero came in by stays open while an arena
// waits, all others shut; places from the game (probe_arena_gates, 020355-gates.log)
public class WayInTests {
    private static Box Bar(float x, float y) => new(x - 0.5f, y - 3.5f, x + 0.5f, y + 3.5f);
    private static Box Lid(float x, float y) => new(x - 3.5f, y - 0.5f, x + 3.5f, y + 0.5f);

    private static bool[] Open(Box[] gates, params (float, float)[] walk) => WayIn.Of(walk, gates, Middle(gates)).Open;

    private static (float, float) Middle(Box[] gates) => // the arena lies between its gates
        gates.Length == 0 ? (0f, 0f) : ((gates.Min(g => g.MinX) + gates.Max(g => g.MaxX)) / 2, (gates.Min(g => g.MinY) + gates.Max(g => g.MaxY)) / 2);

    // Room_Forge
    private static readonly Box[] Forge = { Bar(89.5f, 8.8f), Bar(58.5f, 8.8f) };

    [Fact]
    public void The_gate_walked_through_stays_open_and_the_one_ahead_shuts() {
        Assert.Equal(new[] { false, true }, Open(Forge, (1f, 8f), (55f, 8f), (60f, 8f), (67.6f, 8f)));
        Assert.Equal(new[] { true, false }, Open(Forge, (137f, 14f), (92f, 8f), (88f, 8f), (80.7f, 8f)));
    }

    // Ant_04_mid, Bay_Ship_08, Slab_23: two gates one behind the other; the second shut would lock the hero in
    [Fact]
    public void Two_gates_of_one_passage_both_stay_open() =>
        Assert.Equal(new[] { false, true, false, true },
            Open(new[] { Bar(209.8f, 12.1f), Bar(179.5f, 12.1f), Bar(208.5f, 12.1f), Bar(178.3f, 12.1f) },
                (140f, 9f), (177f, 10f), (181f, 10f), (193.2f, 10f)));

    // Slab_23: from the left a gate at 40, one at 55, the arena at 98; the first one shut would lock the hero in
    [Fact]
    public void A_gate_walked_through_on_the_way_to_the_way_in_stays_open() {
        var gates = new[] { new Box(134.3f, 6.5f, 135.7f, 11.2f), new Box(99.5f, 6.5f, 101.2f, 25.1f),
            new Box(39.7f, 7.5f, 41.1f, 12.2f), new Box(54.3f, 7.5f, 56f, 22f) };
        Assert.Equal(new[] { false, false, true, true },
            WayIn.Of(new[] { (1f, 10f), (38f, 9f), (43f, 9f), (57f, 9f), (96f, 9f) }, gates, (98.2f, 14.8f)).Open);
        // around the arena and in again by the other side: the left gates lie ahead now
        Assert.Equal(new[] { false, true, false, false },
            WayIn.Of(new[] { (1f, 10f), (57f, 9f), (98f, 9f), (102f, 9f), (98f, 9f) }, gates, (98.2f, 14.8f)).Open);
    }

    // Greymoor_04: a hero drops in through the shaft's gate, the side gates nearer to it than that one
    [Fact]
    public void A_hero_from_above_keeps_the_shafts_gate() =>
        Assert.Equal(new[] { false, true, false },
            Open(new[] { Bar(38.5f, 11f), Lid(20.6f, 51.5f), Bar(1.6f, 13.8f) },
                (1f, 53f), (20f, 53f), (20f, 49f), (19f, 11f)));

    [Fact]
    public void The_last_gate_walked_through_counts() =>
        Assert.Equal(new[] { true, false }, Open(Forge, (1f, 8f), (60f, 8f), (56f, 8f), (100f, 30f), (95f, 8f), (85f, 8f)));

    // Shellwood_01b from its right side, Cog_10: no gate on the way: every gate is ahead
    [Fact]
    public void A_way_with_no_gate_shuts_all() {
        Assert.Equal(new[] { false, false }, Open(Forge, (70f, 40f), (70f, 20f)));
        Assert.Equal(-1, WayIn.Of(new[] { (70f, 40f), (70f, 20f) }, Forge, Middle(Forge)).Gate);
    }

    // over the gate, on another floor
    [Fact]
    public void Passing_above_a_gate_is_not_walking_through_it() =>
        Assert.Equal(new[] { false, false }, Open(Forge, (40f, 40f), (70f, 40f), (70f, 20f)));

    // Slab_23's right door: its gates at 100.5 and 101.9, and the hero already stands inside them as it gets control
    [Fact]
    public void Gates_at_the_door_the_hero_came_out_of_stay_open() =>
        Assert.Equal(new[] { true, false, false, true },
            Open(new[] { Bar(100.5f, 9.4f), Bar(55.1f, 10.4f), Bar(53.6f, 10.4f), Bar(101.9f, 9.4f) }, (98.5f, 8.5f), (97f, 8.5f)));

    [Fact]
    public void With_no_walk_or_no_gate_nothing_stays_open() {
        Assert.Equal(new[] { false, false }, Open(Forge));
        Assert.Empty(Open(System.Array.Empty<Box>(), (1f, 1f)));
    }
}
