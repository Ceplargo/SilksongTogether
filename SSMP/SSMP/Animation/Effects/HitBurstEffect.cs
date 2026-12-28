using System.Linq;
using HutongGames.PlayMaker;
using SSMP.Game.Client;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7.1 looks) A hit on a hero at its copy in the other games (<see cref="HitBurst"/>): what the hit played in its
/// player's game, played at the copy from this game's own hero (its prefabs and sound tables are the same): the burst
/// (standard_health_hit, or double health hit with its black-thread or flame kind), the after-damage flame, the wound
/// sound, the take-hit sound, and frost damage's Frost Dmg Pt with its frost wound sound.
/// </summary>
internal class HitBurstEffect : AnimationEffect {
    private const string FrostCopy = "Coop Frost Dmg Pt";

    /// <summary>Each object this effect spawned, by its instance id, with the frame it spawned in (its shakes stay
    /// home: <see cref="HitBurst.CopysShake"/>).</summary>
    private static readonly System.Collections.Generic.Dictionary<int, int> Spawned = new();

    /// <summary>Whether a camera shake's source is one of a copy's hit prefabs in its first frames.</summary>
    internal static bool IsCopysShake(Object? source) {
        // (coop, 0.7.3) one the game has destroyed by then: the switch below still matches it, and its transform throws
        if (source == null) return false;
        var at = source switch { GameObject go => go.transform, Component c => c.transform, _ => null };
        for (; at != null; at = at.parent) {
            if (Spawned.TryGetValue(at.gameObject.GetInstanceID(), out var frame) &&
                HitBurst.CopysShake(frame, Time.frameCount)) return true;
        }

        return false;
    }

    private static GameObject? Mark(GameObject? spawned) {
        if (spawned == null) return null;
        var frame = Time.frameCount;
        foreach (var id in System.Linq.Enumerable.ToList(Spawned.Keys))
            if (!HitBurst.CopysShake(Spawned[id], frame)) Spawned.Remove(id);
        Spawned[spawned.GetInstanceID()] = frame;
        return spawned;
    }

    private static readonly System.Reflection.FieldInfo? AfterDamageEffects = typeof(HeroController).GetField(
        "afterDamageEffectsPrefab", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    private static readonly System.Reflection.FieldInfo? UseHero = typeof(FollowTransform).GetField(
        "useHero", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    /// <inheritdoc/>
    public override byte[]? GetEffectInfo() => null;

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        var kinds = HitBurst.Read(effectInfo);
        var hero = HeroController.SilentInstance;
        if (hero == null) return;
        var at = playerObject.transform.position;
        if (HitBurst.ReadDeath(effectInfo) is var (death, angle, flipped) && HitBurst.ShowsDeaths()) {
            Death(hero, playerObject, death, angle, flipped, at);
        }
        if (kinds.HasFlag(HitBurst.Kinds.Single)) Spawn(hero.takeHitSingleEffectPrefab, at);
        if (kinds.HasFlag(HitBurst.Kinds.Double)) Spawn(hero.takeHitDoubleEffectPrefab, at);
        if (kinds.HasFlag(HitBurst.Kinds.DoubleVoid)) Spawn(hero.takeHitDoubleBlackThreadEffectPrefab, at);
        if (kinds.HasFlag(HitBurst.Kinds.DoubleFlame)) Spawn(hero.takeHitDoubleFlameEffectPrefab, at);
        if (kinds.HasFlag(HitBurst.Kinds.AfterFlame) && AfterDamageEffects?.GetValue(hero) is GameObject flame &&
            Mark(Own(flame, at)) is { } after) {
            // as TakeDamage does: only its Flame child shows
            after.SetActiveChildren(false);
            after.transform.Find("Flame")?.gameObject.SetActive(true);
            // it follows this game's own hero (FollowTransform.useHero, read in its first Start): the copy instead
            if (after.TryGetComponent<FollowTransform>(out var follow) && HitBurst.KeepsActsHome()) {
                UseHero?.SetValue(follow, false);
                follow.Target = playerObject.transform;
            }
        }

        // forcePlay: the hit game's table already let it play; this game's wait and priority are its own hero's
        // (host_frost in hit_burst's run 2026-12-21_111747-pair2: the copy's frost wound refused there)
        if (kinds.HasFlag(HitBurst.Kinds.Wound)) hero.woundAudioTable.SpawnAndPlayOneShot(at, true);
        if (kinds.HasFlag(HitBurst.Kinds.WoundHeavy)) hero.woundHeavyAudioTable.SpawnAndPlayOneShot(at, true);
        if (kinds.HasFlag(HitBurst.Kinds.TakeHit) && hero.AudioCtrl != null && hero.AudioCtrl.takeHit is { clip: { } clip } takeHit) {
            var source = AudioUtil.GetAudioSourceObject(playerObject);
            source.pitch = takeHit.pitch;
            source.volume = takeHit.volume;
            source.PlayOneShot(clip);
        }

        if (kinds.HasFlag(HitBurst.Kinds.WoundFrost)) hero.woundFrostAudioTable.SpawnAndPlayOneShot(at, true);
        if (kinds.HasFlag(HitBurst.Kinds.HazardSound)) hero.hazardDamageAudioTable.SpawnAndPlayOneShot(at, true);
        if (kinds.HasFlag(HitBurst.Kinds.Frost)) Frost(playerObject, hero);
    }

    private static GameObject? Spawn(GameObject? prefab, Vector3 at) => prefab != null ? Mark(prefab.Spawn(at)) : null;

    /// <summary>The hero's hazard death prefabs, in HitBurst's death numbers' order (1: spikes).</summary>
    internal static GameObject?[] Deaths(HeroController hero) => [
        hero.spikeDeathPrefab, hero.coalSpikeDeathPrefab, hero.acidDeathPrefab, hero.lavaDeathPrefab,
        hero.coalDeathPrefab, hero.zapDeathPrefab, hero.sinkDeathPrefab, hero.steamDeathPrefab
    ];

    /// <summary>A hazard death at the copy, as DieFromHazard places it: spikes turned by the hazard's angle, all facing
    /// the way the hero faced. An object of its own, not the pool's, which this game's own deaths use whole.</summary>
    private static void Death(HeroController hero, GameObject playerObject, byte death, float angle, bool flipped, Vector3 at) {
        var prefabs = Deaths(hero);
        if (death > prefabs.Length || prefabs[death - 1] is not { } prefab) return;
        var obj = Mark(Own(prefab, at))!;
        if (HitBurst.KeepsActsHome()) Quiet(obj, hero.gameObject);  // its FSM starts in its first Start, after this
        Dress.PutAs(obj, playerObject);
        Object.Destroy(obj, HitBurst.DeathShows(death));
        if (death <= 2) {
            FSMUtility.SetFloat(obj.GetComponent<PlayMakerFSM>(), "Spike Direction", angle * 57.29578f);
        }

        var scale = hero.transform.localScale;
        obj.transform.localScale = new Vector3(flipped ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x), scale.y, scale.z);
    }

    /// <summary>An object of the copy's own, on as the pool's are (the spike and acid deaths' prefabs are saved off), that
    /// touches and hurts nobody.
    /// Not inlined: CoopQA's spawn log hears it, as it hears the pool's spawns.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static GameObject Own(GameObject prefab, Vector3 at) {
        var obj = Object.Instantiate(prefab, at, prefab.transform.rotation);
        obj.SetActive(true);
        if (!HitBurst.KeepsActsHome()) return obj;
        foreach (var solid in obj.GetComponentsInChildren<Collider2D>(true)) solid.enabled = false;
        foreach (var damager in obj.GetComponentsInChildren<DamageHero>(true)) Object.DestroyImmediate(damager);  // zap's
        return obj;
    }

    /// <summary>Switches off what a death object's FSMs do beyond its picture and sound
    /// (<see cref="HitBurst.KeepsDeathPart"/>), and plays at it the sounds they play at this game's own hero.</summary>
    private static void Quiet(GameObject obj, GameObject hero) {
        foreach (var fsm in obj.GetComponentsInChildren<PlayMakerFSM>(true)) {
            foreach (var action in fsm.FsmStates.SelectMany(state => state.Actions)) {
                if (!HitBurst.KeepsDeathPart(action.GetType().Name)) {
                    action.Enabled = false;
                    continue;
                }

                foreach (var field in action.GetType().GetFields()) {
                    switch (field.GetValue(action)) {
                        case FsmGameObject at when at.Value == hero:
                            field.SetValue(action, new FsmGameObject { Value = obj });
                            break;
                        case FsmOwnerDefault { OwnerOption: OwnerDefaultOption.SpecifyGameObject } at when at.GameObject.Value == hero:
                            field.SetValue(action, new FsmOwnerDefault { OwnerOption = OwnerDefaultOption.UseOwner });
                            break;
                    }
                }
            }
        }
    }

    /// <summary>The Knight Damage FSM's FROST DAMAGE at the copy: its own clone of the hero's Frost Dmg Pt, turned off
    /// and on again.</summary>
    private static void Frost(GameObject playerObject, HeroController hero) {
        var copy = playerObject.transform.Find(FrostCopy)?.gameObject;
        if (copy == null) {
            var frost = hero.damageEffectFSM != null
                ? hero.damageEffectFSM.FsmVariables.GetFsmGameObject("Frost Damage Effect")?.Value
                : null;
            if (frost == null) return;
            copy = Object.Instantiate(frost, playerObject.transform);
            copy.name = FrostCopy;
            copy.transform.localPosition = hero.transform.InverseTransformPoint(frost.transform.position);
        }

        Mark(copy);
        copy.SetActive(false);
        copy.SetActive(true);
    }
}
