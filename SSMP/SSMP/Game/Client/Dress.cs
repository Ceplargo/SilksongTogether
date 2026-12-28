using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.3) Colours a player's dress (<see cref="DressColours"/>) with the hue shift the game's own poisoned tools
/// use (PoisonTintBase): white, grey and black have no hue, so the mask and the needle stay as they are. The sprite keeps
/// the shift for each picture page it draws from, so every crest's clips have it from their first frame.
/// </summary>
internal static class Dress {
    private const string Shift = "CAN_HUESHIFT";
    private static readonly int Tint = Shader.PropertyToID("_Color");
    private static MaterialPropertyBlock Block => field ??= new MaterialPropertyBlock();

    /// <summary>The hero's child that shows Hornet in her place while a cursed bind fails.</summary>
    private const string CursedBind = "Effects/Cursed Bind Hornet";

    /// <summary>This game's own player's colour while they play with others.</summary>
    private static byte _own;

    /// <summary>This game's own hero wears the colour from now on, and each hero made later (a quit to the menu makes a
    /// new one: <see cref="PutOnOwn"/>).</summary>
    public static void Own(byte colour) {
        _own = colour;
        PutOnOwn();
    }

    public static void PutOnOwn() {
        if (HeroController.SilentInstance is not { } hero || !hero) return;
        Put(hero.gameObject, _own);
        if (hero.transform.Find(CursedBind) is { } bind && bind) PutAs(bind.gameObject, hero.gameObject);
    }

    public static void Put(GameObject player, byte colour) =>
        Put(player, DressColours.Hue(colour), DressColours.Gain(colour));

    private static void Put(GameObject player, float hue, float gain) {
        if (player.TryGetComponent<tk2dSprite>(out var sprite)) Put(sprite, hue, gain);
    }

    private static void Put(tk2dSprite sprite, float hue, float gain) {
        // in the renderer's own block, which outlives each page's material: the game's flashes add theirs to it
        var drawn = sprite.GetComponent<Renderer>();
        drawn.GetPropertyBlock(Block);
        if (gain != 1f || Block.HasColor(Tint)) {
            Block.SetColor(Tint, new Color(gain, gain, gain));
            drawn.SetPropertyBlock(Block);
        }

        if (hue == 0f) {
            sprite.DisableKeyword(Shift);
            return;
        }

        if (sprite.CurrentSprite == null) {
            // a copy just made: it draws nothing until its first clip, and draws that in this hue
            (sprite.materialFloats ??= [])[PoisonTintBase.HueShiftPropId] = hue;
            if (!sprite.HasKeyword(Shift)) (sprite.materialKeywords ??= []).Add(Shift);
            return;
        }

        sprite.SetFloat(PoisonTintBase.HueShiftPropId, hue);
        sprite.EnableKeyword(Shift);
    }

    /// <summary>An object that shows a player in their place, as a death's does: its pictures of Hornet get that player's
    /// colour, its fire, acid and sparks do not.</summary>
    public static void PutAs(GameObject shown, GameObject player) {
        if (!player.TryGetComponent<tk2dSprite>(out var worn)) return;
        var wearer = worn.GetComponent<Renderer>();
        var hue = worn.HasKeyword(Shift) ? wearer.sharedMaterial.GetFloat(PoisonTintBase.HueShiftPropId) : 0f;
        wearer.GetPropertyBlock(Block);
        var gain = Block.HasColor(Tint) ? Block.GetColor(Tint).r : 1f;
        foreach (var sprite in shown.GetComponentsInChildren<tk2dSprite>(true)) {
            // its own picture is always Hornet: the zap's is from a page of its own
            if (sprite.CurrentSprite == null || (sprite.gameObject != shown && !Pages.Contains(sprite.Collection))) continue;
            if (hue != 0f) LendShader(sprite, wearer.sharedMaterial.shader);
            Put(sprite, hue, gain);
        }
    }

    /// <summary>A sprite whose shader has no hue shift (the zap's) draws each of its pages with Hornet's shader, on
    /// materials of its own, which the sprite keeps by page.</summary>
    private static void LendShader(tk2dSprite sprite, Shader shader) {
        foreach (var page in sprite.collectionInst.spriteDefinitions.Select(picture => picture.materialInst).Distinct()) {
            if (!page || page.HasProperty(PoisonTintBase.HueShiftPropId)) continue;
            var own = sprite.instancedMaterials ??= [];
            if (!own.ContainsKey(page)) own[page] = new Material(page) { shader = shader };
        }
    }

    /// <summary>This game's own hero's death: the object it spawns, in its first step, is the pool's.</summary>
    public static IEnumerator OwnDeath(IEnumerator death, HeroController hero, params GameObject?[] prefabs) {
        for (var first = true; death.MoveNext(); first = false) {
            if (first && ObjectPool.instance) {
                foreach (var (spawned, prefab) in ObjectPool.instance.spawnedObjects) {
                    if (spawned && prefabs.Contains(prefab)) PutAs(spawned, hero.gameObject);
                }
            }

            yield return death.Current;
        }
    }

    private static (HeroController? Of, HashSet<tk2dSpriteCollectionData> Set) _pages = (null, []);

    /// <summary>The sprite collections Hornet is drawn from, in any crest: read once for each hero the game makes.</summary>
    private static HashSet<tk2dSpriteCollectionData> Pages {
        get {
            var hero = HeroController.instance;
            if (_pages.Of != hero) _pages = (hero, PagesOf(hero));
            return _pages.Set;
        }
    }

    private static HashSet<tk2dSpriteCollectionData> PagesOf(HeroController hero) => hero.configs
        .Concat(hero.specialConfigs)
        .Select(group => group.Config.heroAnimOverrideLib)
        .Append(hero.AnimCtrl.animator.Library)
        .Where(library => library)
        .SelectMany(library => library.clips)
        .SelectMany(clip => clip.frames ?? [])
        .Select(frame => frame.spriteCollection)
        .Where(collection => collection)
        .ToHashSet();
}
