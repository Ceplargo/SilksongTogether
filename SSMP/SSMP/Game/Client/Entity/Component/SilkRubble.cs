using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 looks) Silk Boss's falling boulders (Cradle_03). Her Attack Control and Phase Control send ATTACK or
/// ATTACK LONG to the room's three Rubble Fields (Boss Scene/Rubble Fields/Rubble Field L, M and R), and each field's
/// Rock Spawn spawns a pooled Silk Boulder Mid every 0.25 s at a random x (6.5 units either way) and a Large every
/// 0.9 s (4 units), each boulder showing one of its three sprites at random. Room objects, not entities: the friend's
/// copy of her sends the friend's own fields the event, so the same boulders fell at other places in each game (up to
/// 35 units apart, one on a ledge while the other fell on, HITSJ2 on a test PC, 2026-12-12) and each player was hurt
/// by rocks the other's screen did not show. The scene host's copied event carries a seed, and every game's spawns from
/// that field draw from it: the same place and sprite for the same boulder. Unity-free, so it is tested without the
/// game; the hook is in SilkRubble.Hook.cs.
/// </summary>
internal static partial class SilkRubble {
    /// <summary>The fields' parent under Boss Scene.</summary>
    public const string FieldsParent = "Rubble Fields";

    /// <summary>The fields an ATTACK starts.</summary>
    public static readonly string[] Fields = ["Rubble Field L", "Rubble Field M", "Rubble Field R"];

    /// <summary>A field's seed for its present attack, and how many boulders each of its spawn actions spawned since.</summary>
    private static readonly Dictionary<int, (int Seed, Dictionary<int, int> Spawns)> Seeds = new();

    /// <summary>Whether this object is one of her Rubble Fields.</summary>
    public static bool IsField(string? parent, string name) =>
        parent == FieldsParent && Array.IndexOf(Fields, name) >= 0;

    /// <summary>The switch a twin skips: each game's fields draw their own random places again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SeedsAlike() => true;

    /// <summary>
    /// The register event her Control (Rerise Roar), Attack Control (Catch, Roar Antic) and Phase Control (Stagger Hit,
    /// Death Hit) send to stop the fields and her Spike Floors; only Cradle_03 listens for it (every room dump). SSMP did
    /// not pass it on, so the friend's fields went on dropping boulders the host's had stopped (10 friend-only boulders
    /// after a forced Roar Antic, pair 4, 2026-12-12_133348).
    /// </summary>
    public const string ClearEvent = "ATTACK CLEAR";

    /// <summary>Whether a SendEventToRegister of this event goes on to the other games' listeners.</summary>
    public static bool PassesClear(string? name) => name == ClearEvent && ClearsAlike();

    /// <summary>The switch a twin skips: her ATTACK CLEAR stays the scene host's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ClearsAlike() => true;

    /// <summary>A field's attack starts on this seed: its spawns count from the first again.</summary>
    public static void Take(int field, int seed) => Seeds[field] = (seed, new Dictionary<int, int>());

    /// <summary>
    /// The seed for the next boulder a field's spawn action makes (the action's place in its state), or null when the
    /// field has no seed (no scene host's word yet, or the switch off): then it draws as the game does.
    /// </summary>
    public static int? SpawnSeed(int field, int action) {
        if (!SeedsAlike() || !Seeds.TryGetValue(field, out var record)) {
            return null;
        }

        record.Spawns.TryGetValue(action, out var spawn);
        return Mix(record.Seed, action, spawn);
    }

    /// <summary>A field's spawn action made its boulder: the next draws on the next seed.</summary>
    public static void Spawned(int field, int action) {
        if (Seeds.TryGetValue(field, out var record)) {
            record.Spawns.TryGetValue(action, out var spawn);
            record.Spawns[action] = spawn + 1;
        }
    }

    /// <summary>Each seeded spawn action's present wave: how far in it was last seen, and its boulders so far.</summary>
    private static readonly Dictionary<(int Field, int Action), (float Last, int Spawns)> Waves = new();

    /// <summary>
    /// (0.7.3) Whether a seeded field's next boulder falls this frame, elapsed seconds into its wave of length seconds.
    /// The game's own timer loses what a long frame ran over and keeps what a wave left for the next one, so after one
    /// frame stop a wave and the field's next ran 0.11 and 0.14 s apart in the two games, a boulder short. Here each
    /// falls at its own time from the wave's start, one a frame at most, and none is due as the wave ends.
    /// </summary>
    public static bool Due(int field, int action, float elapsed, float frequency, float length) {
        if (!Waves.TryGetValue((field, action), out var wave) || elapsed < wave.Last) {
            wave = default;
        }

        var next = (wave.Spawns + 1) * frequency;
        var due = elapsed >= next && next < length - 0.001f;
        Waves[(field, action)] = (elapsed, wave.Spawns + (due ? 1 : 0));
        return due;
    }

    /// <summary>Forget every field's seed and wave (the hooks are taken off).</summary>
    public static void Clear() {
        Seeds.Clear();
        Waves.Clear();
    }

    /// <summary>FNV-1a over the three numbers: the same in every game.</summary>
    public static int Mix(int seed, int action, int spawn) {
        var hash = 2166136261u;
        foreach (var value in new[] { seed, action, spawn }) {
            for (var shift = 0; shift < 32; shift += 8) {
                hash = unchecked((hash ^ (uint) ((value >> shift) & 0xFF)) * 16777619u);
            }
        }

        return unchecked((int) hash);
    }
}
