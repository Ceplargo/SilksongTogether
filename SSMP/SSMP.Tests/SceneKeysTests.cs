using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

/// <summary>Each listed room's enemies as the game hashed them (ids-[room].txt, written by tools/checks/probe_scene_ids.py
/// on a build that hashed the room under its own name): the key, each object from the root as name|x|y|z with each
/// place's bits, and its id.</summary>
public class SceneKeysTests {
    public static TheoryData<string> Rooms => new(SceneKeys.Suffixes.Keys);

    private static List<((string Name, float X, float Y, float Z)[] Chain, ushort Id)> Recorded(string room) =>
        File.ReadLines(Path.Combine(AppContext.BaseDirectory, $"ids-{room}.txt")).Where(l => l.Length > 0).Select(line => {
            var at = line.LastIndexOf(" -> ", StringComparison.Ordinal);
            var chain = line[(room.Length + 2)..at].Split(" / ").Select(part => {
                var p = part.Split('|');
                float Place(int i) => BitConverter.Int32BitsToSingle(int.Parse(p[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                return (p[0], Place(1), Place(2), Place(3));
            }).ToArray();
            return (chain, ushort.Parse(line[(at + 4)..], CultureInfo.InvariantCulture));
        }).ToList();

    // the record is the game's own, and it has the fault the list is for
    [Theory]
    [MemberData(nameof(Rooms))]
    public void A_listed_rooms_own_name_gives_two_enemies_one_id(string room) {
        var recorded = Recorded(room);
        Assert.Equal(recorded.Select(r => r.Id), recorded.Select(r => PreMadeIds.Hash(room, r.Chain)));
        Assert.NotEqual(recorded.Count, recorded.Select(r => r.Id).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Rooms))]
    public void A_listed_rooms_key_gives_every_enemy_its_own_id(string room) {
        var ids = Recorded(room).Select(r => PreMadeIds.Hash(SceneKeys.Of(room), r.Chain)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Any_other_room_is_hashed_under_its_own_name() => Assert.Equal("Tut_01", SceneKeys.Of("Tut_01"));
}
