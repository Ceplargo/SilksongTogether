using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) Grand Mother Silk's six floor spikes (Cradle_03, Spike Floors: Spike Floor 1 to 6, FSM Control), from her
/// fifth phase on. Her own FSM sent them up in the scene host's game alone, so one player was hurt by spikes the other
/// never saw (NOTES 3748). The other games follow the host's as stage objects (ThrownComponent.StageFollowed), and wait
/// for its word, not their own random delay (OwnPauses). A nail that rattles them, or a hero they hurt, brings them down
/// early, and only that player's own game knows of it: a follower's floor leaves the event to the scene host's
/// (PropHits, kind 7), whose floor takes it for every game. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class SilkSpikes {
    /// <summary>What holds them, under the enemy's parent.</summary>
    public const string Holder = "Spike Floors";

    /// <summary>What a player's own nail or hurt hero sends a floor, by its number in the message.</summary>
    private static readonly string[] Events = ["TINK", "TINK HEAVY", "HERO SPIKED"];

    /// <summary>The number of a player's event, or null.</summary>
    public static byte? NumberOf(string? sent) => Array.IndexOf(Events, sent) is var i and >= 0 ? (byte) i : null;

    /// <summary>The event of that number, or null.</summary>
    public static string? EventOf(byte number) => number < Events.Length ? Events[number] : null;

    /// <summary>Whether an event of a follower's own player on this object goes to the scene host instead. The event is
    /// compared first: the hook sees every event sent to an FSM, and a Unity name is a new string.</summary>
    public static bool IsPlayers(string? sent) => sent != null && NumberOf(sent) != null;

    /// <summary>Whether an object is one of the floors.</summary>
    public static bool IsFloor(string name) => name.Length == 13 && name.StartsWith("Spike Floor ", StringComparison.Ordinal) && name[12] is >= '1' and <= '6';

    /// <summary>Whether the scene host's floor takes a follower's event in this state: only while its spikes are up. One
    /// that came as they went down would send a floor at rest through its way down again (HERO SPIKED is global).</summary>
    public static bool Takes(string? state) => state is "Yank" or "Slam" or "Spikes Out" or "Tink";

    /// <summary>
    /// Whether the scene host's floor takes a follower's touch: one of this rise (<paramref name="seen"/>, the last update
    /// of the host's the follower had, is no older than <paramref name="rise"/>, the first with this rise), and each once
    /// (<paramref name="hit"/>, its own number, not in <paramref name="counted"/>, this rise's so far): the network may
    /// bring a message late or twice.
    /// </summary>
    public static bool Counts(string? state, ushort seen, ushort rise, int hit, ISet<int> counted) =>
        Takes(state) && (short) (seen - rise) >= 0 && counted.Add(hit);

    /// <summary>The switch the twin skips: each game's own floors, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
