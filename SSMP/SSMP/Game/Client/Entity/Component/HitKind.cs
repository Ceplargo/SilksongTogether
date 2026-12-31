using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) What kind of hit made a health drop, sent with the change (HealthManagerComponent): its attack type, nail
/// element and hit effects type, or None for a drop no hit made (damage over time, a direct change). The game that plays
/// another game's drops as hits (B's mirror, and the scene host's MissedHits) plays that kind, or no hit for None: every
/// drop played as a nail hit, so a tool's hit or a lasting damage on a boss showed on the friend's screen with the
/// nail's sound and slash flash (boss round six's probe; bosses Task 11). Unity-free, so it is tested without the game.
/// </summary>
internal static class HitKind {
    /// <summary>A drop no hit made.</summary>
    public const int None = 0;

    private const int Seen = 1 << 24;

    private const int ToolBit = 26;  // after Tick's

    /// <summary>
    /// (0.7.1 hits) A drop a damage tick made (HealthManager.ApplyTagDamage: poison, burning): no hit, so it plays as None
    /// does, but the scene host's game sends its enemy the events a tick sends (HealthManagerComponent.SendsTicks).
    /// </summary>
    public const int Tick = 1 << 25;

    /// <summary>A hit's kind: each part a byte (the game's enum values), and the tool's three damage flags.</summary>
    public static int Pack(int attack, int element, int effects, int tool = 0) =>
        Seen | attack & 0xFF | (element & 0xFF) << 8 | (effects & 0xFF) << 16 | (tool & 7) << ToolBit;

    /// <summary>
    /// (0.7.4) The hit's ToolDamageFlags (Shredding, Spearing, Searing): what an enemy it kills leaves for the Huntress
    /// (HealthManager.DieDropFling). 0 for a hit of no such tool, a tick and a drop no hit made.
    /// </summary>
    public static int Tool(int kind) => kind >> ToolBit & 7;

    /// <summary>
    /// (0.7.4) Every game readies what a tool's kill leaves by the hit it was sent, not by its own hits alone. Not inlined:
    /// morsels' twin skips it, and the drop comes out in the killer's game only, or nowhere.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CarriesTool() => true;

    public static bool IsHit(int kind) => (kind & Seen) != 0;

    public static bool IsTick(int kind) => (kind & Tick) != 0;

    /// <summary>
    /// The note a tick leaves: a hit noted in this frame or the one before and not sent yet keeps its kind (the hit
    /// plays, with its own TOOK DAMAGE), else the drop is a tick.
    /// </summary>
    public static int TickOver(int kind, int notedFrame, int frame) => frame - notedFrame <= 1 && IsHit(kind) ? kind : Tick;

    public static (int Attack, int Element, int Effects) Unpack(int kind) =>
        (kind & 0xFF, kind >> 8 & 0xFF, kind >> 16 & 0xFF);

    /// <summary>
    /// The kind a drop goes with: the hit noted in its frame or the frame before (its health is sent the frame after),
    /// else None (a hit that took no health, a blocked one, does not lend its kind to a later drop).
    /// </summary>
    public static int ForDrop(int kind, int notedFrame, int frame) => frame - notedFrame <= 1 ? kind : None;

    /// <summary>A drop is played as its own kind of hit. Not inlined: hit_kinds' twin skips it (every drop a nail hit).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Plays() => true;
}
