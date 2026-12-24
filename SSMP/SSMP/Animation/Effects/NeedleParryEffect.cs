using SSMP.Game.Client;
using SSMP.Internals;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7.1 hits) Another player's needle parried an enemy's blade (<see cref="NeedleParry"/>): its clang, its flash
/// and, while its place is on this screen (the rule, <see cref="ShakeView"/>), its shake. The places are the
/// sent ones. The parry's push, invulnerability and freeze stay the parrying player's.
/// </summary>
internal class NeedleParryEffect : AnimationEffect {
    /// <inheritdoc/>
    public override byte[]? GetEffectInfo() => null;

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (!NeedleParry.ShowsAtOthers() || NeedleParry.Read(effectInfo) is not var (x, y, flashX, flashY, small)) return;
        var z = playerObject.transform.position.z;
        global::GlobalSettings.Effects.NailClashParrySound.SpawnAndPlayOneShot(new Vector3(x, y, z));
        var flash = small ? global::GlobalSettings.Effects.NailClashParryEffectSmall : global::GlobalSettings.Effects.NailClashParryEffect;
        if (flash) flash.Spawn(new Vector3(flashX, flashY, z));
        if (ShakeView.Shakes(true, RemoteShakes.InView(new Vector3(flashX, flashY, z)), ShakeView.OnlyInView())) {
            global::GlobalSettings.Effects.NailClashTinkShake.DoShake(GameManager.instance, shouldFreeze: false);
        }
    }
}
