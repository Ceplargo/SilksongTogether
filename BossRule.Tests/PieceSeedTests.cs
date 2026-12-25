using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.1 world, NOTES 3231; 0.7.2, NOTES 3440) Which of the game's barrels throw their lava rock, by BreakDraws' roll:
/// each one on about half of the visits, as the game's own 50%, and a room's barrels apart from each other.</summary>
public class PieceSeedTests {
    [Fact]
    public void Each_rock_flies_on_about_half_of_the_visits_whatever_the_rooms_others_do() {
        var rooms = Rocks.Split('\n').Select(l => l.Trim().Split(": ", 2)).ToDictionary(p => p[0], p => p[1].Split(" | "));
        Assert.Equal((29, 118), (rooms.Count, rooms.Sum(r => r.Value.Length)));
        var numbers = new System.Random(1);
        var visits = Enumerable.Range(0, 2000).Select(_ => numbers.Next()).ToArray();
        foreach (var (room, paths) in rooms) {
            var flew = paths.Select(p => visits.Select(n => Roll(DrawNumber.RockSeed(room, p, n) + 1) > 50).ToArray()).ToArray();
            for (var i = 0; i < flew.Length; i++) {
                Assert.InRange(flew[i].Count(f => f), 900, 1100);
                for (var j = 0; j < i; j++) Assert.InRange(flew[i].Zip(flew[j], (a, b) => a == b).Count(same => same), 850, 1150);
            }
        }
    }

    [Fact]
    public void The_roll_is_Unitys() =>  // four of Dock_02's barrels as read in the game with the path alone (2026-12-22_063035)
        Assert.Equal([16, 48, 98, 87], new[] { "brk_barrel_03 (2)", "brk_barrel_03 (4)", "brk_barrel_04 (3)", "brk_barrel_04 (4)" }
            .Select(path => Roll(SmashRule.Seed(path) + 1)));

    // UnityEngine.Random.InitState(seed), then Range(1, 100): xorshift128, its state filled by an LCG
    private static int Roll(int seed) {
        unchecked {
            var s = new uint[4];
            s[0] = (uint) seed;
            for (var i = 1; i < 4; i++) s[i] = 1812433253u * s[i - 1] + 1u;
            var t = s[0] ^ (s[0] << 11);
            t ^= t >> 8;
            return (int) (1 + (s[3] ^ (s[3] >> 19) ^ t) % 99);
        }
    }

    // every breakable that throws a DF Lava Rock and rolls whether it hides (each one's settings read in the game,
    // probe_rock_facts, 2026-12-22; the others always throw it, or never)
    private const string Rocks = """
        Aqueduct_07: brk_barrel_04
        Bellshrine_05: Black Thread States Thread Only Variant/Black Thread World/brk_barrel_03 (1) | Black Thread States Thread Only Variant/Normal World/brk_barrel_03
        Bellway_Peak: brk_barrel_04
        Bellway_Peak_02: brk_barrel_04
        Bone_East_01: brk_barrel_03 | brk_barrel_03 (1) | brk_barrel_03 (3) | brk_barrel_04 (2) | brk_barrel_04 (4)
        Bone_East_03: brk_barrel_03 | brk_barrel_03 (1) | brk_barrel_03 (2)
        Bone_East_05: Black Thread States Thread Only Variant/Black Thread World/brk_barrel_04 (1) | Black Thread States Thread Only Variant/Normal World/brk_barrel_04 | brk_barrel_04 (1)
        Bone_East_12: brk_barrel_03 (1) | brk_barrel_03 (2)
        Bone_East_13: brk_barrel_03 | brk_barrel_03 (1) | brk_barrel_03 (2) | brk_barrel_03 (3) | brk_barrel_04 | brk_barrel_04 (1) | brk_barrel_04 (2)
        Dock_01: brk_barrel_03 | brk_barrel_03 (6) | brk_barrel_03 (8) | brk_barrel_03 (9) | brk_barrel_04 | brk_barrel_04 (1)
        Dock_02: brk_barrel_03 | brk_barrel_03 (2) | brk_barrel_03 (3) | brk_barrel_03 (4) | brk_barrel_03 (5) | brk_barrel_04 (10) | brk_barrel_04 (11) | brk_barrel_04 (12) | brk_barrel_04 (13) | brk_barrel_04 (2) | brk_barrel_04 (3) | brk_barrel_04 (4) | brk_barrel_04 (5)
        Dock_02b: brk_barrel_03 (6) | brk_barrel_03 (7) | brk_barrel_04 | brk_barrel_04 (15) | brk_barrel_04 (17) | brk_barrel_04 (19) | brk_barrel_04 (20) | brk_barrel_04 (21) | brk_barrel_04 (22) | brk_barrel_04 (6) | brk_barrel_04 (7) | brk_barrel_04 (8) | brk_barrel_04 (9)
        Dock_03: brk_barrel_03 | brk_barrel_03 (1) | brk_barrel_03 (2) | brk_barrel_03 (4) | brk_barrel_03 (5) | brk_barrel_03 (6) | brk_barrel_03 (7) | brk_barrel_04 | brk_barrel_04 (1) | brk_barrel_04 (2) | brk_barrel_04 (3) | brk_barrel_04 (5) | brk_barrel_04 (7) | brk_barrel_04 (8)
        Dock_03c: brk_barrel_03 (7) | brk_barrel_04 (7)
        Dock_04: Black Thread States Thread Only Variant/Black Thread World/brk_barrel_04 (1) | Black Thread States Thread Only Variant/Normal World/brk_barrel_03 | Black Thread States Thread Only Variant/Normal World/brk_barrel_04
        Dock_05: Black Thread States Thread Only Variant/Black Thread World/brk_barrel_03 (4) | Black Thread States Thread Only Variant/Normal World/brk_barrel_03 (3)
        Dock_06_Church: brk_barrel_03
        Dock_08: brk_barrel_03 (1) | brk_barrel_03 (3) | brk_barrel_03 (4) | brk_barrel_03 (5) | brk_barrel_04 | brk_barrel_04 (1)
        Dock_09: brk_barrel_03 | brk_barrel_03 (1) | brk_barrel_04
        Dock_12: brk_barrel_03 | brk_barrel_04
        Dock_14: brk_barrel_03 | brk_barrel_04
        Dock_15: brk_barrel_03 | brk_barrel_04
        Library_11b: Library_11b_top/brk_barrel_04 (2)
        Room_Forge: brk_barrel_03 | brk_barrel_03 (1) | brk_barrel_03 (2) | brk_barrel_03 (3) | brk_barrel_04 | brk_barrel_04 (1) | brk_barrel_04 (2) | brk_barrel_04 (3) | brk_barrel_04 (4)
        Under_02: brk_barrel_04
        Under_13: brk_barrel_03 | brk_barrel_04 | brk_barrel_04 (1)
        Under_18: brk_barrel_03 | brk_barrel_04
        Under_19c: brk_barrel_03 (1)
        Ward_03: GameObject (4)/brk_barrel_03 | GameObject (4)/brk_barrel_03 (1) | GameObject (4)/brk_barrel_03 (2) | GameObject (4)/brk_barrel_03 (3) | GameObject (4)/brk_barrel_03 (4) | GameObject (4)/brk_barrel_03 (5) | GameObject (4)/brk_barrel_03 (6)
        """;
}
