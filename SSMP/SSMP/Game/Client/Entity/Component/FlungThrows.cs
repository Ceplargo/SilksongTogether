using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) What an enemy's own throws fling in turn, which every game flung on its own: by the enemy's name, the names its
/// throws start with and the name of what they fling. The Widow's vertical slashes each fling a bell up
/// (FlingObjectsFromGlobalPool, at a random speed and angle), her harp shots each move to a random place first, and each
/// bell picks its own size, so the friend's flew up to 7.9 units from the host's, hurting, for up to 2.2 s (NOTES 337).
/// The Last Judge's charge drops a bomb at her Bomb Point, then one every 0.2 s (SpawnObjectFromGlobalPoolOverTime);
/// the other games dropped theirs on their own timer at their copy's point, so under lag a row ran one bomb past the
/// host's or put two in one place (NOTES 339). A Rock Roller's corpse throws 3 bombs as it explodes (Control /
/// Explode: SpawnObjectFromGlobalPool, then SetVelocity2d at a random speed), each game its own: one that landed
/// at a ledge's edge rolled off in the friend's game and blew up 1 s later 5 units away, the host's explosion
/// missing there (7 of 65 recorded Rock Roller rows; 0.3.21 Task 12). The scene host's game follows each flung one as
/// a thrown object; the other games put their own back and show the scene host's. Unity-free, so it is tested without
/// the game.
/// </summary>
internal static class FlungThrows {
    /// <summary>The spawner FSM index a flung object is sent with (no FSM of the enemy spawned it).</summary>
    public const byte Marker = 254;

    private static readonly Dictionary<string, (string[] Throwers, string Flung)> Table = new() {
        ["Spinner Boss"] = (["Spinner_vertical_slash", "Spinner BellShot"], "Spinner AtkBell"),
        ["Last Judge"] = (["Last Judge"], "Last Judge Charge Bomb"),
        ["Rock Roller"] = (["Corpse Rock Roller"], "Rock Roller Bomb"),
        // (0.6 enemies A, Task 4) its Throw state flings its globe (FlingObjectsFromGlobalPool): each game ran its own,
        // so one that broke on that game's own player flew on in the other's for up to 1 s (NOTES 951)
        ["Lightbearer"] = (["Lightbearer"], "Lightbearer Globe Projectile"),
        // (0.6 enemies B, NOTES 1244) the Bell Eater's Spit Floor and Spit Roof fling a shot every 0.1 to 0.2 s at a random
        // speed (FlingObjectsFromGlobalPoolVelTime, FlingObjectsFromGlobalPoolTime): the other games' replay flung its
        // own, so the friend's shots flew 6 to 9 units from the host's 1 s on, hurting (NOTES 1098)
        ["Giant Centipede Head"] = (["Giant Centipede Head"], "Shot Giant Centipede"),
        // (0.6 world A) Plasmified Zango's Shake states fling Lifeblood Projectiles at random speeds
        // (FlingObjectsFromGlobalPoolVelTime): each game flung its own, 19.1 units apart after 1 s (NOTES 1098, 1260)
        ["Blue Assistant"] = (["Blue Assistant"], "Lifeblood Projectile"),
        // (0.6 enemies B, NOTES 1246) the Black Thread World's Crawlspace turrets (Crawl_03, Crawl_03b): Shoot flings a
        // Lifeblood Projectile from each of three points every 0.3 s at random speeds (FlingObjectsFromGlobalPoolVelTime);
        // each game flung its own, up to 7 units apart 1 s on, in every order
        ["Bone Worm BlueTurret"] = (["Bone Worm BlueTurret"], "Lifeblood Projectile"),
        // (0.6 enemies B, Task 10 Step 1a) Lost Lace's Summon Bullets FSM puts each Summon Bullet where the scene host's
        // went (SetPosition2d), and each bullet flings an Abyss Bullet (FlingObjectsFromGlobalPool), each game its own:
        // one that burst on the host's hero flew on to the floor in the friend's game (Abyss_Cocoon, 4 of 24)
        ["Lost Lace Boss"] = (["Lost Lace Summon Bullet"], "Abyss Bullet"),
        // (0.6 enemies B, Task 10 Step 1a) Memory_Coral_Tower's Coral Bubble Brute flings Coral Bubbles at random speeds
        // and angles (Bub Cloud, Stomp, Charge: FlingObjectsFromGlobalPoolTime; Stomp Land, Charge Bonk:
        // FlingObjectsFromGlobalPool), each game its own: 14 to 18.5 units apart 1 s on in every order. The room has three
        // brutes; each bubble goes to the one that flung it (Owner)
        ["Coral Bubble Brute"] = (["Coral Bubble Brute"], "Coral Bubble"),
        // (0.6 world A, NOTES 1270) Dust_02's Roachfeeder Short: its Caltrop Ball breaks in step in both games, and its
        // Break flings two Caltrops from its Burst child (FlingObjectsFromGlobalPool, speed 15 to 20), each game its own:
        // up to about 20 units apart 1.5 s on, each a hurt box for about 9.5 s
        ["Roachfeeder Short"] = (["Caltrop Ball"], "Caltrop"),
        // (0.6 enemies B, Task 11 Step 4) Library_13's Tormented Trobbio drops a Delayed Pop Explosion every 0.15 s in
        // his Tornado state (SpawnObjectFromGlobalPoolOverTime at Tornado Pop Spawn Point), and so do his Tornado
        // projectiles' rising columns, each game its own. The other games' copy of the state timed its own pops from the
        // state's arrival: one the host's game dropped 0.01 s before it left the state never came in the friend's game
        // (run 2026-12-05_071723-sweep-pair2), and under lag one came that the host's never had, a hurt box out of step
        // either way. His name starts his tornadoes' ("Tormented Trobbio Tornado(Clone)"), so their pops follow too
        ["Tormented Trobbio"] = (["Tormented Trobbio"], "Delayed Pop Explosion Trobbio"),
        // (0.7.3) the Bay's large gull flings a glob as Lightbearer its globe (FlingObjectsFromGlobalPool)
        ["Bay Gull Large"] = (["Bay Gull Large"], "Bay Gull Glob"),
        // (0.7.3) the Huge Gull's Poo, Poo Side and Poo Shoot fling globs at random speeds (FlingObjectsFromGlobalPool)
        ["Bay Gull Huge"] = (["Bay Gull Huge"], "Bay Gull Glob"),
        // (0.7.3) the Pirate Captain's last part: a row of flares falls from a side picked at random (Bay_Treasure_Island)
        ["Flare Dropper"] = (["Flare Dropper"], "Pirate_Flare")
    };

    /// <summary>(coop, 0.6) A table entry by the enemy's name, or by its base name: a room's numbered one
    /// ("Lightbearer (1)") and a spawned one ("Lightbearer(Clone)") are the listed enemy.</summary>
    private static bool Entry(string enemy, out (string[] Throwers, string Flung) entry) {
        if (Table.TryGetValue(enemy, out entry)) return true;
        var name = enemy;
        while (name.EndsWith("(Clone)")) name = name.Substring(0, name.Length - "(Clone)".Length);
        var open = name.LastIndexOf(" (", StringComparison.Ordinal);
        if (open > 0 && name.EndsWith(")") && name.Length > open + 3 &&
            name.Substring(open + 2, name.Length - open - 3).All(char.IsDigit)) name = name.Substring(0, open);
        return Table.TryGetValue(name, out entry);
    }

    /// <summary>Whether an enemy of this name has throws that fling something followed.</summary>
    /// <summary>
    /// (0.6 enemies B, Task 10 Step 1a) Which flinging component tracks a flung object: of those whose enemy's entry names
    /// its thrower and what it flung (Matches), the one whose own object threw it (Owns), else the first. A room with two
    /// of one enemy matched by name alone: Memory_Coral_Tower's three Coral Bubble Brutes' bubbles all went to the first,
    /// a brute out of the fight. -1 when none matches.
    /// </summary>
    public static int Owner(IReadOnlyList<(bool Matches, bool Owns)> components) {
        var first = -1;
        for (var i = 0; i < components.Count; i++) {
            if (!components[i].Matches) continue;
            if (components[i].Owns) return i;
            if (first < 0) first = i;
        }

        return first;
    }

    public static bool Has(string enemy) => Entry(enemy, out _);

    /// <summary>The name of what this enemy's throws fling (the pool prefab's), or null.</summary>
    public static string? Flung(string enemy) => Entry(enemy, out var entry) ? entry.Flung : null;

    /// <summary>Whether an object of this name (a pooled one ends in "(Clone)") is one of this enemy's throws.</summary>
    public static bool ThrownBy(string enemy, string thrower) =>
        Entry(enemy, out var entry) && System.Array.Exists(entry.Throwers, thrower.StartsWith);

    /// <summary>Whether an object of this name (a pooled one ends in "(Clone)") is what this enemy's throws fling.
    /// </summary>
    public static bool IsFlungObject(string enemy, string name) =>
        Entry(enemy, out var entry) && name.StartsWith(entry.Flung);

    /// <summary>
    /// Whether another game makes a copy of a flung throw from the scene host's update: once per throw, until the scene
    /// host's update ends it. A copy that finished first (the Last Judge's bomb recycled itself before the host's did)
    /// is not made again: put straight into the host's flare, a second one hurt where the host's game had none.
    /// </summary>
    public static bool NeedsCopy(bool hasCopy, bool copiedBefore) => !hasCopy && !copiedBefore;

    /// <summary>Whether a followed object's spawner says it was flung by one of the enemy's throws.</summary>
    public static bool IsFlung(byte spawnerFsm) => spawnerFsm == Marker;

    /// <summary>The spawner state a flung pickup is sent with (a throw's is 0).</summary>
    public const byte PickupKind = 1;

    /// <summary>
    /// (coop, 0.3.21) The pickups an enemy's death flings (FlingObject at a random speed and angle), each game its own: a
    /// Rock Roller's corpse leaves the Rock Rollers wish's item (Control / Spawn Pickup: CreateObject "Collectable Item
    /// Pickup Instant", named "Rock Roller_item_Rock Rollers", then FlingObject), and the two games' landed up to 11 units
    /// apart, once on the floor below (wish_message; the project 2026-11-10 19:23: one pickup for both players,
    /// falling and landing the same way on both screens). By the enemy's name, the names that fling them and the start
    /// of the pickup's name.
    /// </summary>
    private static readonly Dictionary<string, (string[] Throwers, string Prefix)> Pickups = new() {
        ["Rock Roller"] = (["Corpse Rock Roller"], "Rock Roller_item_")
    };

    /// <summary>Whether a flung object is one of this enemy's death pickups, flung by one of its throwers.</summary>
    public static bool IsPickup(string enemy, string thrower, string name) =>
        Pickups.TryGetValue(enemy, out var entry) && name.StartsWith(entry.Prefix) &&
        System.Array.Exists(entry.Throwers, thrower.StartsWith);

    /// <summary>Whether a followed object's spawner state says it is a flung pickup.</summary>
    public static bool IsPickupKind(byte spawnerState) => spawnerState == PickupKind;

    /// <summary>
    /// (coop, 0.3.21) The spawner state a followed enemy item drop is sent with (HealthManager.SpawnItemDrop); its action
    /// byte is the drop's index in the enemy's drop table (DropIndex).
    /// </summary>
    public const byte DropKind = 2;

    /// <summary>Whether a followed object's spawner state says it is an enemy's item drop.</summary>
    public static bool IsDropKind(byte spawnerState) => spawnerState == DropKind;

    /// <summary>
    /// (coop, 0.3.21) Whether this enemy's HealthManager item drops are followed: the scene host's roll decides, the other
    /// games show its item (the project 2026-11-10 20:31: The Marrow's Pilgrims drop the Pilgrim Rags wish's Pilgrim
    /// Rag, a shared count; rag_drop's red, 220353-pair2: the host's rag alone). shortcut: by name, The Marrow's Pilgrims;
    /// add an enemy here when another wish item drops from one.
    /// </summary>
    public static bool DropsFollowed(string enemy) => enemy.StartsWith("Pilgrim");

    /// <summary>
    /// (coop, 0.3.21) Whether a fling (FlingUtils.FlingObject) goes out as a followed drop: only an item drop's, inside
    /// HealthManager.SpawnItemDrop, with its index in the drop table. Money (rosaries, shell shards: SpawnCurrency)
    /// stays each game's own (money may lie differently).
    /// </summary>
    public static bool SendsFling(bool inItemDrop, byte? dropIndex) => inItemDrop && dropIndex != null;

    /// <summary>A drop's index in a drop table (its groups' drops one after another), or null (none, or past a byte).</summary>
    public static byte? DropIndex<T>(IEnumerable<IEnumerable<T>> groups, Func<T, bool> isIt) =>
        groups.SelectMany(g => g).Select((d, i) => (d, i)).Where(p => isIt(p.d) && p.i < byte.MaxValue)
            .Select(p => (byte?) p.i).FirstOrDefault();

    /// <summary>The drop at that index in a drop table (DropIndex), or the default.</summary>
    public static T? DropAt<T>(IEnumerable<IEnumerable<T>> groups, byte index) =>
        groups.SelectMany(g => g).Skip(index).FirstOrDefault();
}

/// <summary>
/// (coop, 0.3.21) Pairs the other games' own flung pickups, held back unflung, with the scene host's numbered ones, in the
/// order each comes: either may come first (the scene host's update a round trip late, or this game's corpse late).
/// </summary>
internal sealed class PickupPairs<T> where T : class {
    private readonly Queue<T> _own = new();
    private readonly Queue<byte> _host = new();

    /// <summary>This game's own pickup came: the scene host's number it now follows, or null until one comes.</summary>
    public byte? Own(T own) {
        if (_host.Count > 0) return _host.Dequeue();
        _own.Enqueue(own);
        return null;
    }

    /// <summary>The scene host's pickup came: this game's own pickup to follow it, or null until one comes.</summary>
    public T? Host(byte number) {
        if (_own.Count > 0) return _own.Dequeue();
        _host.Enqueue(number);
        return null;
    }

    /// <summary>Forgets both: this game's own pickups no host's came for, given back to show as its own.</summary>
    public List<T> Clear() {
        var unpaired = new List<T>(_own);
        _own.Clear();
        _host.Clear();
        return unpaired;
    }
}
