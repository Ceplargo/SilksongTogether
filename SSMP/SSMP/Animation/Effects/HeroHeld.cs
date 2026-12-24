using SSMP.Game.Client;
using SSMP.Internals;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7 looks, C10) A player held inside a boss's attack (Lace's Cross Slash), sent by that player's game with
/// the attack object's name (<see cref="HeldHero"/>): this game's own active object of that name nearest the player's
/// copy turns on its held-hero child, which its own Wound clip then plays, until that object goes.
/// </summary>
internal class HeroHeld : AnimationEffect {
    /// <inheritdoc/>
    public override byte[]? GetEffectInfo() => null;

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (HeldHero.Read(effectInfo) is not { } name) return;
        Transform? nearest = null;
        var best = float.MaxValue;
        foreach (var fsm in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) {
            var attack = fsm.transform;
            if (attack.name != name || attack.Find(HeldHero.Child) is not { } held) continue;
            var far = (attack.position - playerObject.transform.position).sqrMagnitude;
            if (far >= best) continue;
            best = far;
            nearest = held;
        }

        if (nearest == null) return;
        nearest.gameObject.SetActive(true);
        if (!nearest.parent.TryGetComponent<OffWithAttack>(out _)) nearest.parent.gameObject.AddComponent<OffWithAttack>();
    }

    /// <summary>Turns the held-hero child off again when its attack object goes, as its own Init does.</summary>
    internal class OffWithAttack : MonoBehaviour {
        private void OnDisable() {
            if (transform.Find(HeldHero.Child) is { } held) held.gameObject.SetActive(false);
            Destroy(this);
        }
    }
}
