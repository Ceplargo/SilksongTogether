using HutongGames.PlayMaker.Actions;
using SSMP.Game.Client;
using SSMP.Internals;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7 looks, C10) A caught player's thread sphere, sent by its game when it spawns one at its own hero
/// (<see cref="CatchSpheres"/>): the same sphere spawns at that player's copy in this game. The prefabs are this game's
/// own, from its hero's Roar and Wound States.
/// </summary>
internal class CatchSphere : AnimationEffect {
    /// <summary>The two sphere prefabs, found once in this game's hero's wound FSM.</summary>
    private static GameObject? _small, _large;

    /// <summary>(0.7 looks) The spheres shown at each copy, by number (CatchSpheres.Seen).</summary>
    private static readonly CatchSpheres.Seen Shown = new();

    /// <inheritdoc/>
    public override byte[]? GetEffectInfo() => null;

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        var kind = CatchSpheres.Read(effectInfo);
        if (kind == 0) return;
        // (0.7 looks) a repeat of a sphere this copy already showed (SphereRepeats)
        if (!Shown.First(playerObject.GetInstanceID(), CatchSpheres.Number(effectInfo), Time.unscaledTimeAsDouble)) return;
        var prefab = Prefab(kind);
        if (prefab) prefab!.Spawn(playerObject.transform.position, Quaternion.identity);
    }

    /// <summary>The sphere prefab of this kind, from this game's hero's Roar and Wound States, or null.</summary>
    private static GameObject? Prefab(byte kind) {
        if (!_small || !_large) {
            var hero = HeroController.instance;
            var fsm = hero ? PlayMakerFSM.FindFsmOnGameObject(hero.gameObject, "Roar and Wound States") : null;
            if (fsm == null) return null;
            foreach (var state in fsm.FsmStates) {
                foreach (var action in state.Actions) {
                    var spawned = action switch {
                        SpawnObjectFromGlobalPoolOverTime overTime => overTime.gameObject.Value,
                        SpawnObjectFromGlobalPool once => once.gameObject.Value,
                        _ => null
                    };
                    switch (CatchSpheres.Kind(spawned ? spawned!.name : null)) {
                        case 1: _small = spawned; break;
                        case 2: _large = spawned; break;
                    }
                }
            }
        }

        return kind == 2 ? _large : _small;
    }
}
