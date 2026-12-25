using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7.2) A player's needle element (Flintslate's fire or poison, the Salt Satchel's salt) on the copies of their
/// slashes, as the game draws it on the hero's own: the tint, the effect on the slash and its sound
/// (NailAttackBase.SetNailImbuement and OnPlaySlash), and a needle art's tint and effects (HeroExtraNailSlash and
/// HeroNailImbuementEffect, which read this game's own hero's element, so they are taken off the copy).
/// </summary>
internal static class NeedleElement {
    /// <summary>
    /// The twin's switch (needle_element): false draws every copied slash plain, and a copied needle art in this game's
    /// own hero's element.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Draws() => true;

    /// <summary>The element a slash was sent with.</summary>
    public static NailElements Of(ISet<SlashBase.SlashEffect> effects) {
        var salt = effects.Contains(SlashBase.SlashEffect.Salt);
        if (effects.Contains(SlashBase.SlashEffect.Flintslate)) return salt ? NailElements.FireSalt : NailElements.Fire;
        if (effects.Contains(SlashBase.SlashEffect.FlintslatePollip)) {
            return salt ? NailElements.PoisonSalt : NailElements.Poison;
        }

        return salt ? NailElements.Salt : NailElements.None;
    }

    /// <summary>
    /// A copied slash drawn in its element. The effect goes on the player's attacks, where the slash is: the copy of the
    /// slash is destroyed as its clip ends, the game's own stays, and its embers fly on.
    /// </summary>
    /// <param name="slash">The copy of the slash, already in its place and size.</param>
    /// <param name="attacks">The player's attacks object, which outlives the slash.</param>
    /// <param name="effects">The effects the slash was sent with.</param>
    /// <param name="turn">The effect's angle on the slash: -90 on an up slash, 45 on a down slash, else 0.</param>
    public static void DrawSlash(
        GameObject slash, GameObject attacks, ISet<SlashBase.SlashEffect> effects, float turn = 0f
    ) {
        if (!Draws()) return;
        var configs = HeroController.instance.NailImbuement.nailConfigs;
        // the copy is made from this hero's own slash: swung at this moment it has their tint and effect on it
        for (var i = slash.transform.childCount - 1; i >= 0; i--) {
            var child = slash.transform.GetChild(i).gameObject;
            foreach (var own in configs) {
                if (own && own.SlashEffect && child.name == own.SlashEffect.name + "(Clone)") {
                    Object.DestroyImmediate(child);
                    break;
                }
            }
        }

        var config = configs[(int) Of(effects)];
        if (slash.GetComponent<tk2dSprite>() is { } sprite) sprite.color = config ? config.NailTintColor : Color.white;
        if (!config) return;
        if (config.SlashEffect) {
            var effect = config.SlashEffect.Spawn(slash.transform, Vector3.zero, Quaternion.identity).transform;
            effect.localScale = Vector3.one;
            effect.localEulerAngles = new Vector3(0f, 0f, turn);
            // a Shaman's slash flies on and is kept until its particles are done: they fly with it
            if (!slash.GetComponent<NailSlashTravel>()) effect.SetParent(attacks.transform, true);
        }

        config.ExtraSlashAudio.SpawnAndPlayOneShot(slash.transform.position, vibrate: false);
    }

    /// <summary>A copied needle art drawn in its player's element, before it comes on.</summary>
    /// <param name="strike">The copy of the needle art, under the player's attacks object.</param>
    /// <param name="effects">The effects it was sent with.</param>
    public static void DrawArt(GameObject strike, ISet<SlashBase.SlashEffect> effects) {
        if (!Draws()) return;
        // the Witch's salt rides on the hero while it shows: on this game's own, as copied
        var hero = HeroController.instance.transform;
        foreach (var part in strike.GetComponentsInChildren<ParticleSystemAutoDisable>(true)) {
            if (part.setParentWhileActive == hero) part.setParentWhileActive = strike.transform.parent.parent;
        }

        var element = Of(effects);
        var config = HeroController.instance.NailImbuement.GetConfig(element);
        var tint = config == null ? Color.white : config.NailTintColor;
        foreach (var slash in strike.GetComponentsInChildren<HeroExtraNailSlash>(true)) {
            var sprites = slash.tintSprites;
            var tk2dSprites = slash.tintTk2dSprites;
            Object.DestroyImmediate(slash);
            foreach (var sprite in sprites) {
                if (sprite) sprite.color = tint;
            }

            foreach (var sprite in tk2dSprites) {
                if (sprite) sprite.color = tint;
            }
        }

        foreach (var effect in strike.GetComponentsInChildren<HeroNailImbuementEffect>(true)) {
            var shown = effect.nailElement == element;
            var parts = effect.activateObjects;
            Object.DestroyImmediate(effect);
            foreach (var part in parts) {
                if (!part) continue;
                // the hero's own pooled ones (a Witch's spins), copied along, perhaps still on from its last strike
                foreach (Transform other in part.transform.parent) {
                    if (other.name == part.name + "(Clone)") other.gameObject.SetActive(false);
                }

                part.SetActive(shown);
            }
        }
    }
}
