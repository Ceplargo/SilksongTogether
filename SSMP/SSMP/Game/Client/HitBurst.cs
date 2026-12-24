using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.1 looks; known-differences row 343) A hit on a hero at its copy in the other games: the hit player's game
/// alone spawns the hit's burst (HeroController.TakeDamage: standard_health_hit, double health hit and its black-thread or
/// flame kind, the after-damage flame) and plays its wound sound, and its frost damage shows the hero's Frost Dmg Pt
/// (DoSpecialDamage, the Knight Damage FSM's FROST DAMAGE); both play the hero's take-hit sound (HeroSounds.TAKE_HIT). That game sends what its own hit
/// played as a player effect, as ItemGetReaction does, and the copies play the same at that player. A hit that did not
/// land plays nothing there, so nothing is sent. Unity-free, so it is tested without the game.
/// </summary>
internal static class HitBurst {
    /// <summary>What a hit played in its player's game, one bit each.</summary>
    [Flags]
    public enum Kinds : ushort {
        None = 0,
        Single = 1,
        Double = 2,
        DoubleVoid = 4,
        DoubleFlame = 8,
        AfterFlame = 16,
        Wound = 32,
        WoundHeavy = 64,
        Frost = 128,
        TakeHit = 256,
        WoundFrost = 512,
        HazardSound = 1024
    }

    /// <summary>The kinds a hit played: each burst whose spawned count rose while the hit ran, the wound and take-hit
    /// sounds it played, and frost damage's effect. Its wound sounds (Wound, WoundHeavy, WoundFrost) are set apart, only
    /// when that game's sound table let them play.</summary>
    public static Kinds Of(int single, int dbl, int dblVoid, int dblFlame, int afterFlame, bool wound, bool woundHeavy,
        bool takeHit, bool frost) =>
        (single > 0 ? Kinds.Single : 0) | (dbl > 0 ? Kinds.Double : 0) | (dblVoid > 0 ? Kinds.DoubleVoid : 0) |
        (dblFlame > 0 ? Kinds.DoubleFlame : 0) | (afterFlame > 0 ? Kinds.AfterFlame : 0) | (wound ? Kinds.Wound : 0) |
        (woundHeavy ? Kinds.WoundHeavy : 0) | (takeHit ? Kinds.TakeHit : 0) | (frost ? Kinds.Frost : 0);

    /// <summary>How many of each prefab are out of the pool, all in one walk of the pool's list: the hooks ask before and
    /// after every hit, and the game's own count walks it once per prefab.</summary>
    public static int[] Counts<T>(IEnumerable<T> spawned, T?[] prefabs) where T : class {
        var counts = new int[prefabs.Length];
        foreach (var of in spawned) {
            for (var i = 0; i < prefabs.Length; i++) {
                if (prefabs[i] != null && ReferenceEquals(of, prefabs[i])) counts[i]++;
            }
        }

        return counts;
    }

    /// <summary>Whether the game refuses a hit before it plays anything: TakeDamage returns at once for an enemy's hit
    /// (HazardType ENEMY, NON_HAZARD or EXPLOSION) while its CanTakeDamage is false. A hero in an enemy's box is asked
    /// again every frame.</summary>
    public static bool Refused(bool canTakeDamage, bool enemyHit) => enemyHit && !canTakeDamage;

    /// <summary>The effect info of a hit, or null when it played nothing (a hit that did not land).</summary>
    public static byte[]? Info(Kinds kinds) => kinds == Kinds.None ? null : [(byte) kinds, (byte) ((ushort) kinds >> 8)];

    /// <summary>The effect info of a hit that was also a hazard death (DieFromHazard): its death prefab's number
    /// (1 and up; 0: none), the hazard's angle (its source's rotation.z, spikes turn by it) and whether the hero faced
    /// left (its scale's x below 0).</summary>
    public static byte[]? Info(Kinds kinds, byte death, float angle, bool flipped) {
        if (death == 0) return Info(kinds);
        var a = (short) System.Math.Round(System.Math.Max(-3.2767f, System.Math.Min(3.2767f, angle)) * 10000f);
        return [(byte) kinds, (byte) ((ushort) kinds >> 8), death, (byte) a, (byte) (a >> 8), flipped ? (byte) 1 : (byte) 0];
    }

    /// <summary>The kinds an effect info names; None when it is not one.</summary>
    public static Kinds Read(byte[]? info) =>
        info is { Length: 2 or 6 } ? (Kinds) (info[0] | info[1] << 8) : Kinds.None;

    /// <summary>The hazard death an effect info names, or null when none.</summary>
    public static (byte death, float angle, bool flipped)? ReadDeath(byte[]? info) =>
        info is { Length: 6 } && info[2] != 0
            ? (info[2], (short) (info[3] | info[4] << 8) / 10000f, info[5] != 0)
            : null;

    /// <summary>Whether this game sends its hero's hits. Not inlined: hit_burst's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Sends() => true;

    /// <summary>How many frames after a copy spawned one of a hit's prefabs its camera shakes stay home: they start in
    /// its first frame or two (double health hit's on enabling, a death prefab's FSM on its start; hit_burst's run
    /// 2026-12-21_135506-pair2). shortcut: a pooled prefab the local hero spawns again within this many frames of the
    /// copy's would lose its shake too; the copies' effects last far longer.</summary>
    public const int ShakeFrames = 10;

    /// <summary>Whether a shake in frame <paramref name="frame"/> comes from a copy's prefab spawned in
    /// <paramref name="spawned"/> (the hit player's own shake: never at a copy).</summary>
    public static bool CopysShake(int spawned, int frame) => frame >= spawned && frame - spawned <= ShakeFrames;

    /// <summary>The rule's switch. Not inlined: hit_burst+shake's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsShakesHome() => true;

    /// <summary>Whether a copy shows a hazard death's prefab. Not inlined: hit_burst+death's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsDeaths() => true;

    /// <summary>Whether an action of a death object's FSM still runs in a copy's: its own picture, movement and sound.
    /// The rest acts on the game it runs in: LAVA DEATH and KNIGHT SPIKE HIT (the room's platforms and rising lava),
    /// HAZARD DAMAGE to that game's hero, zap's DamageHeroDirectly (a health point and a respawn for that game's hero),
    /// GameManager's freeze and SaveLevelState, the shake and the flash (NOTES 3211).
    /// A list of what stays, so an action the game adds later is off.</summary>
    public static bool KeepsDeathPart(string action) => action is "PlayRandomAudioClipTableV3" or "PlayAudioEvent"
        or "AudioPlayerOneShotSingle" or "PlayParticleEmitterChildren" or "Tk2dPlayAnimation" or "Tk2dPlayFrame"
        or "GetOwner" or "ActivateGameObject" or "SetVelocity2d" or "DecelerateV2" or "SetGravity2dScale"
        or "RandomFloatEither" or "SetVelocityAsAngle" or "FaceDirection" or "Wait" or "NextFrameEvent" or "RecycleSelf";

    /// <summary>How long a copy's death object shows, in seconds: until its hero is back (0.9 to 1.1 s in hit_burst's
    /// runs; DieFromHazard waits 0.5 s more for zap, 6). Its own end waits for this game's hero to respawn.</summary>
    public static float DeathShows(byte death) => death == 6 ? 1.5f : 1f;

    /// <summary>The switch for what a copy's hit or death object does besides showing and sounding: a death's acts
    /// (<see cref="KeepsDeathPart"/>), a double hit's freeze, the flame's following of this game's hero. Not inlined:
    /// hit_burst+quiet's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsActsHome() => true;
}
