using System;
using System.Collections;
using System.Collections.Generic;
using GlobalSettings;
using SSMP.Fsm;
using SSMP.Util;
using SSMP.Internals;
using SSMP.Networking.Packet;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Animation.Effects;

/// <summary>
/// Abstract base class for the animation effect of nail slashes.
/// </summary>
internal abstract class SlashBase : ParryableEffect {
    /// <summary>(coop, 0.7.2) The hero's object of the Seafarer's heavy tear.</summary>
    private const string HeavyTearName = "Slash Tear Heavy";

    /// <inheritdoc/>
    public abstract override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo);

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() {
        return GetSlashEffectInfo();
    }

    /// <summary>
    /// Get animation effect info for slashes. Also used by <see cref="NeedleStrike"/>.
    /// </summary>
    /// <param name="repeat">(coop, 0.3.21) The hero's clip started again for the same attack: no new slash.</param>
    /// <param name="nailArt">(coop, 0.7.2) A needle art, the only one the Salt Satchel's salt shows on.</param>
    /// <returns>A byte array containing effect info.</returns>
    public static byte[] GetSlashEffectInfo(bool repeat = false, bool nailArt = false) {
        var crestType = CrestTypeExt.FromInternal(PlayerData.instance.CurrentCrestID);
        var slashEffects = new HashSet<SlashEffect>();
        if (crestType == CrestType.Beast && HeroController.instance.warriorState.IsInRageMode) {
            slashEffects.Add(SlashEffect.BeastRageMode);
        }

        // (coop, 0.7 update) the game's 1.1 build has no CurrentElement; a slash's element, its new Salt mixes with it
        var currentElement = HeroController.instance.NailImbuement.GetCurrentElement(includeNailArt: nailArt);
        if (currentElement is NailElements.Fire or NailElements.FireSalt) {
            slashEffects.Add(SlashEffect.Flintslate);
        } else if (currentElement is NailElements.Poison or NailElements.PoisonSalt) {
            slashEffects.Add(SlashEffect.FlintslatePollip);
        }

        if (currentElement is NailElements.Salt or NailElements.FireSalt or NailElements.PoisonSalt) {
            slashEffects.Add(SlashEffect.Salt);
        }

        if (Gameplay.LongNeedleTool.IsEquipped) {
            slashEffects.Add(SlashEffect.Longclaw);
        }

        if (repeat) {
            slashEffects.Add(SlashEffect.Repeat);
        }

        if (HeroController.instance.IsUsingQuickening) {
            slashEffects.Add(SlashEffect.Quick);
        }

        // on when the tear's clip starts only if this tear is the upgraded crest's heavy one (Crest Attacks' Tear Type?)
        if (crestType.IsSeafarer() && HeroController.instance.transform.Find("Attacks/Seafarer/" + HeavyTearName) is
                { gameObject.activeSelf: true }) {
            slashEffects.Add(SlashEffect.HeavyTear);
        }

        var packet = new Packet();
        packet.WriteBitFlag(slashEffects);

        // (coop, 0.7.2) the Shaman's slashes fly further along the hero's own movement (NailSlashTravel.Travel)
        if (crestType == CrestType.Shaman) {
            var velocity = HeroController.instance.Body.linearVelocity;
            packet.Write(velocity.x);
            packet.Write(velocity.y);
        }

        return packet.ToArray();
    }

    /// <summary>
    /// (coop, 0.3.21) Whether a copied slash marked <see cref="SlashEffect.Repeat"/> (its hero's clip started again for
    /// the same attack, SSMP.Game.Client.SlashRepeatRule) makes no slash. The friend's game played the host's one swing as
    /// two slashes 17 ms apart, each hitting Geo Rock 2 (Task 12's world sweep over Bone_16), so the rock broke a swing
    /// early there.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool PlaysOnce() => true;

    /// <summary>
    /// Plays the slash animation for the given player.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player.</param>
    /// <param name="crestType">The type of crest the player is using.</param>
    /// <param name="effectInfo">A byte array containing effect info.</param>
    /// <param name="type">The type of nail slash.</param>
    protected void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo, SlashType type) {
        if (effectInfo == null || effectInfo.Length < 1) {
            Logger.Error("Could not get null or empty effect info for SlashBase");
            return;
        }

        var packet = new Packet(effectInfo);
        var slashEffects = packet.ReadBitFlag<SlashEffect>();

        // (coop, 0.3.21) one slash per attack: its clip started again for the same attack makes none (PlaysOnce)
        if (slashEffects.Contains(SlashEffect.Repeat) && PlaysOnce()) {
            Logger.Debug($"(coop) slash {type} of {playerObject.name} again for the same attack: no slash");
            return;
        }

        // the length, not the crest: a crest change can arrive after the slash that follows it
        Play(playerObject, type, crestType, slashEffects, effectInfo.Length > 1 ? ReadVelocity(packet) : Vector2.zero);
    }

    /// <summary>
    /// (coop, 0.7.2) Put a copy of one of this player's own flying slashes where the slash starts: copied while their own
    /// is in the air, it started from there and flew twice as far.
    /// </summary>
    internal static void AtItsStart(GameObject copy, GameObject own) {
        if (own.GetComponent<NailSlashTravel>() is { hasStarted: true } travel) {
            copy.transform.localPosition = travel.initialLocalPos;
            copy.transform.localScale = travel.initialLocalScale;
        }
    }

    /// <summary>
    /// (coop, 0.7.2) Speed up the clip a copy of a player just started for this swing, as the game does the hero's own
    /// under Flea Brew (<see cref="QuickSwing"/>).
    /// </summary>
    internal static void SpeedBody(GameObject playerObject, AnimationClip clip, CrestType crestType, byte[]? effectInfo) {
        if (effectInfo is not { Length: > 0 } ||
            !AnimationUtil.GetConfigsFromCrestType(crestType, out var configGroup, out _) || configGroup == null) {
            return;
        }

        var config = configGroup.Config;
        var speed = QuickSwing.Of(
            new Packet(effectInfo).ReadBitFlag<SlashEffect>().Contains(SlashEffect.Quick),
            QuickSwing.SpeedsBody(clip, config.DownSlashType == HeroControllerConfig.DownSlashTypes.Slash),
            config.QuickAttackSpeedMult
        );
        var animator = playerObject.GetComponent<tk2dSpriteAnimator>();
        if (speed != 1f && animator.CurrentClip != null) animator.ClipFps = animator.CurrentClip.fps * speed;
    }

    /// <summary>(coop, 0.7.2) The hero's velocity as it slashed, after the flags in a Shaman's slash.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static Vector2 ReadVelocity(Packet packet) => new(packet.ReadFloat(), packet.ReadFloat());

    /// <summary>
    /// Plays the slash animation for the given player.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player.</param>
    /// <param name="type">The type of nail slash.</param>
    /// <param name="crestType">The type of crest used by the player.</param>
    /// <param name="slashEffects">Effects for the slash, such as the fire effect from Flintslate or being in bind
    /// mode from the Beast crest.</param>
    protected void Play(
        GameObject playerObject, SlashType type, CrestType crestType, ISet<SlashEffect> slashEffects,
        Vector2 heroVelocity = default
    ) {
        var isInBeastRageMode = slashEffects.Contains(SlashEffect.BeastRageMode);

        if (type >= SlashType.Tear && slashEffects.Contains(SlashEffect.HeavyTear)) {
            PlayHeavyTear(playerObject, type);
            return;
        }

        if (!AnimationUtil.GetConfigsFromCrestType(
                crestType, 
                out var configGroup,
                out var overrideGroup,
                isInBeastRageMode
        ) || configGroup == null) {
            return;
        }

        var nailAttackBase = GetNailAttackBase(
            type, 
            crestType, 
            isInBeastRageMode, 
            configGroup, 
            overrideGroup
        );

        if (nailAttackBase == null) {
            Logger.Error("Cannot play animation with null NailSlash");
            return;
        }

        // Get the attacks gameObject from the player object
        var playerAttacks = playerObject.FindGameObjectInChildren("Attacks");
        if (playerAttacks == null) {
            Logger.Warn("Player object does not have player attacks child, cannot play slash");
            return;
        }

        var slashParent = new GameObject("Slash Parent");
        slashParent.transform.SetParent(playerAttacks.transform);
        slashParent.SetActive(false);
        slashParent.transform.localPosition = Vector3.zero;
        slashParent.transform.localScale = Vector3.one;

        // Instantiate the slash gameObject from the given prefab
        // and use the attack gameObject as transform reference
        var slashObj = Object.Instantiate(nailAttackBase.gameObject, slashParent.transform);
        AtItsStart(slashObj, nailAttackBase.gameObject);
        slashObj.layer = AttackLayer;
        // slashObj.tag = "Nail Beam"; // Add if we want to disable hitting other peoples interactable objects

        var nailSlash = slashObj.GetComponent<NailSlash>();
        var downSpike = slashObj.GetComponent<Downspike>();
        var heroDownAttack = slashObj.GetComponent<HeroDownAttack>();
        var audio = slashObj.GetComponent<AudioSource>();
        var poly = slashObj.GetComponent<PolygonCollider2D>();
        var mesh = slashObj.GetComponent<MeshRenderer>();
        var anim = slashObj.GetComponent<tk2dSpriteAnimator>();
        
        // Figure out the direction of the slash
        var dir = type switch {
            SlashType.Dash or SlashType.Normal or SlashType.DashAlt or SlashType.NormalAlt
                or SlashType.Tear or SlashType.TearAlt or SlashType.TearDash =>
                playerObject.transform.localScale.x > 0 ? 180f : 0f,
            SlashType.Wall => playerObject.transform.localScale.x > 0 ? 0f : 180f,
            SlashType.Down or SlashType.DownAlt or SlashType.DownSpike or SlashType.TearDown => 270f,
            SlashType.Up or SlashType.TearUp => 90f,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        ChangeAttackDirection(slashObj, dir);

        string animName;
        Vector3 scale;
        var speed = 1f;
        if (nailSlash != null) {
            speed = QuickSwing.Of(
                slashEffects.Contains(SlashEffect.Quick), nailSlash.isAffectedByQuickening, configGroup.Config.QuickAttackSpeedMult
            );
            animName = nailSlash.animName;
            scale = nailSlash.scale;

            Object.DestroyImmediate(nailSlash);
        } else if (downSpike != null) {
            animName = downSpike.animName;
            scale = downSpike.scale;

            Object.DestroyImmediate(downSpike);
        } else {
            throw new InvalidOperationException("Both NailSlash and Downspike are null components on slash object");
        }

        // For some attacks in crests, down slashes and down spikes, the "HeroDownAttack" component exists which will
        // interfere with the local player, so we instead put a custom variant on the object and remove the original
        if (heroDownAttack) {
            slashObj.AddComponent<RemoteHeroDownAttack>();

            Object.DestroyImmediate(heroDownAttack);
        }

        // (coop, 0.7.2) the Seafarer's slashes tell their hero of a hit by state machine (hook on, bounce up), and a
        // copy's would tell this player's own
        if (crestType.IsSeafarer()) {
            foreach (var fsm in slashObj.GetComponents<PlayMakerFSM>()) {
                Object.DestroyImmediate(fsm);
            }
        }

        slashParent.SetActive(true);

        var relAudioSource = AudioUtil.GetAudioSourceObject(playerObject);
        relAudioSource.transform.parent = slashParent.transform;
        relAudioSource.PlayOneShot(audio.clip);

        mesh.enabled = true;

        HandleSlashSpriteAnimation(anim, poly, mesh, crestType, slashParent, animName, speed);

        var longclaw = slashEffects.Contains(SlashEffect.Longclaw);
        
        if (crestType == CrestType.Shaman) {
            var castEffectObjName = type switch {
                SlashType.Normal or SlashType.NormalAlt => "Shaman_blade_cast_effect Slash",
                SlashType.Down => "Shaman_blade_cast_effect DownSlash",
                SlashType.Up => "Shaman_blade_cast_effect UpSlash",
                SlashType.Wall => "Shaman_blade_cast_effect WallSlash",
                _ => null
            };
            
            if (castEffectObjName != null) {
                var castEffectObj = GetGameObjectInCrestObjectFromName(configGroup, castEffectObjName);
                if (castEffectObj != null) {
                    var newCastEffectObj = Object.Instantiate(castEffectObj, slashParent.transform);
                    newCastEffectObj.SetActive(true);
                }
            }
            
            PlayNailSlashTravel(slashObj, longclaw, slashParent, heroVelocity);
        } else {
            // This method is in the else for the Shaman crest check, because Shaman crest handles Longclaw differently
            ApplyLongclawMultiplier(longclaw, type, slashObj, scale);
        }

        if (ServerSettings.IsPvpEnabled && ShouldDoDamage) {
            AddDamageHeroComponent(slashObj, ServerSettings.NeedleDamage);
        }

        FixRemoteAttack(slashObj);

        NeedleElement.DrawSlash(slashObj, playerAttacks, slashEffects, dir switch { 90f => -90f, 270f => 45f, _ => 0f });
    }

    /// <summary>
    /// (coop, 0.7.2) The upgraded Seafarer crest's heavy tear on the player, as Crest Attacks' Tear Heavy shows it: its own
    /// object in place of the tear's slash. Without its camera shake, freeze and hit, which are the tearing player's.
    /// </summary>
    private static void PlayHeavyTear(GameObject playerObject, SlashType type) {
        var own = HeroController.instance.transform.Find("Attacks/Seafarer/" + HeavyTearName);
        var attacks = playerObject.FindGameObjectInChildren("Attacks");
        if (own == null || attacks == null) {
            Logger.Warn("Could not find the heavy tear or the player's attacks object");
            return;
        }

        // off until its parts are taken off: the hero's own may be on
        var holder = new GameObject("Slash Parent");
        holder.SetActive(false);
        holder.transform.SetParent(attacks.transform, false);
        var tear = Object.Instantiate(own.gameObject, holder.transform);
        tear.DestroyComponent<CameraControlAnimationEvents>();
        tear.DestroyGameObjectInChildren("freezer");
        tear.DestroyGameObjectInChildren("enemy damager");
        // Crest Attacks' SF Hook, SF Hook Wall and SF Hook Dash put it at the first place, SF Alt Hook at the second
        var alt = type is SlashType.TearAlt;
        tear.transform.localPosition = alt ? new Vector3(1.14f, -0.83f) : new Vector3(0.88f, 0.52f);
        tear.SetActive(true);
        holder.SetActive(true);
        tear.GetComponent<Animator>().Play(alt ? "Regular" : "Alt", 0, 0f);
        holder.DestroyAfterTime(5f);
    }

    /// <summary>
    /// Apply the Longclaw multiplier to the given slash object.
    /// </summary>
    /// <param name="longclaw">Whether Longclaw is equipped for this slash.</param>
    /// <param name="type">The type of the slash.</param>
    /// <param name="slashObj">The game object corresponding to the slash.</param>
    /// <param name="scale">The normal scale of the slash.</param>
    protected void ApplyLongclawMultiplier(bool longclaw, SlashType type, GameObject slashObj, Vector3 scale) {
        if (longclaw) {
            var multiplier = Gameplay.LongNeedleMultiplier;
            if (type == SlashType.Up) {
                multiplier = new Vector2(multiplier.y, multiplier.x);
            }

            slashObj.transform.localScale = new Vector3(scale.x * multiplier.x, scale.y * multiplier.y, scale.z);
        } else {
            slashObj.transform.localScale = scale;
        }
    }

    /// <summary>
    /// Gets the NailAttackBase component from the given parameters. This is then used as a template for playing
    /// the slash animation according to its behaviour. Can be overridden by extending classes to get a different
    /// base.
    /// </summary>
    /// <returns>A nullable NailAttackBase instance.</returns>
    protected virtual NailAttackBase? GetNailAttackBase(
        SlashType type,
        CrestType crestType,
        bool isInBeastRageMode,
        HeroController.ConfigGroup configGroup,
        HeroController.ConfigGroup? overrideGroup
    ) {
        // For some reason the animation for the normal slash is used with the alt slash NailSlash component and
        // vice versa. So for the first two slash types, the NailSlash component is switched.
        // This is also the case for the normal down slash and alt down slash for the Wanderer crest.
        switch (type) {
            case SlashType.Normal:
                return GetPropertyFromConfigGroup(configGroup, overrideGroup, group => group.AlternateSlash);
            case SlashType.NormalAlt:
                return GetPropertyFromConfigGroup(configGroup, overrideGroup, group => group.NormalSlash);
            case SlashType.Up:
                return GetPropertyFromConfigGroup(configGroup, overrideGroup, group => group.UpSlash);
            case SlashType.Wall:
                return GetPropertyFromConfigGroup(configGroup, overrideGroup, group => group.WallSlash);
            case SlashType.Down:
                switch (crestType) {
                    case CrestType.Wanderer:
                        return GetPropertyFromConfigGroup(
                            configGroup, overrideGroup, group => group.AltDownSlash);
                    case CrestType.Reaper:
                    case CrestType.Witch:
                    case CrestType.Architect:
                        return GetNailSlashInCrestObjectFromName(configGroup, "DownSlash New");
                    case CrestType.Beast:
                        return GetNailSlashInCrestObjectFromName(
                            configGroup,
                            isInBeastRageMode ? "SpinSlash Rage" : "SpinSlash"
                        );
                    case CrestType.Shaman:
                        return GetNailSlashInCrestObjectFromName(configGroup, "DownSlash");
                    case CrestType.Seafarer:
                    case CrestType.SeafarerV2:
                        return GetNailSlashInCrestObjectFromName(configGroup, "Downstab");
                }

                break;
            case SlashType.DownAlt:
                return GetPropertyFromConfigGroup(configGroup, overrideGroup, group => group.DownSlash);
            case SlashType.DownSpike:
                return GetPropertyFromConfigGroup(configGroup, overrideGroup, group => group.Downspike);
            case SlashType.Dash:
                if (crestType == CrestType.Reaper) {
                    return GetNailSlashInCrestObjectFromName(
                        configGroup,
                        "DashUpper Slash"
                    );
                }

                if (crestType == CrestType.Beast) {
                    return GetNailSlashInCrestObjectFromName(
                        configGroup,
                        isInBeastRageMode ? "DashSlash Rage" : "DashSlash"
                    );
                }

                if (crestType == CrestType.Shaman) {
                    return GetNailSlashInCrestObjectFromName(
                        configGroup,
                        "DashSlash"
                    );
                }

                if (crestType.IsSeafarer()) {
                    return GetNailSlashInCrestObjectFromName(configGroup, "Dash Stab");
                }

                return GetPropertyFromConfigGroup<NailAttackBase>(
                    configGroup, 
                    overrideGroup, 
                    group => GetNailAttackBaseComponentFromObject(group.DashStab)
                );
            case SlashType.DashAlt:
                return GetPropertyFromConfigGroup<NailAttackBase>(
                    configGroup, 
                    overrideGroup, 
                    group => GetNailAttackBaseComponentFromObject(group.DashStabAlt)
                );
            case SlashType.Tear:
                return GetNailSlashInCrestObjectFromName(configGroup, "Slash Tear");
            case SlashType.TearAlt:
                return GetNailSlashInCrestObjectFromName(configGroup, "AltSlash Tear");
            case SlashType.TearUp:
                return GetNailSlashInCrestObjectFromName(configGroup, "UpSlash Tear");
            case SlashType.TearDown:
                return GetNailSlashInCrestObjectFromName(configGroup, "Downstab Tear");
            case SlashType.TearDash:
                return GetNailSlashInCrestObjectFromName(configGroup, "Dash Attack Tear");
            default:
                Logger.Error($"Cannot play animation for unknown nail slash: {type}");
                break;
        }

        return null;
    }

    /// <summary>
    /// Separate method that handles only the sprite animation of the nail slash, which is overridden in
    /// <see cref="DownSpike"/>, which uses a slightly different way of playing and handling the sprite animation.
    /// </summary>
    protected virtual void HandleSlashSpriteAnimation(
        tk2dSpriteAnimator anim,
        PolygonCollider2D poly,
        MeshRenderer mesh,
        CrestType crestType,
        GameObject slashParent,
        string animName,
        float speed
    ) {
        // (coop, 0.7.2) copied from this game's own hero's slash, whose box may be on right now
        if (poly && SlashBox.StartsOff()) poly.enabled = false;

        var animTriggerCounter = 0;
        anim.AnimationEventTriggered = (_, clip, frame) => {
            if (!SlashBox.Counts(clip.frames[frame].eventInfo)) return;

            ++animTriggerCounter;
            if (!poly) return; // (coop, 0.7.2) a tear has no box: the game hits the hooked enemy itself

            if (animTriggerCounter == 1) {
                poly.enabled = true;
            }

            if (animTriggerCounter == 2) {
                poly.enabled = false;
            }
        };
        anim.AnimationCompleted = (_, _) => {
            if (poly) poly.enabled = false;
            mesh.enabled = false;
            anim.AnimationEventTriggered = null;

            if (crestType != CrestType.Shaman) {
                Object.Destroy(slashParent);
            }
        };

        var clipByName = anim.GetClipByName(animName);
        anim.Play(clipByName, Mathf.Epsilon, clipByName.fps * speed);
    }

    /// <summary>
    /// Get the <see cref="NailAttackBase"/> component from the given game object. Can be either a
    /// <see cref="NailSlash"/> or <see cref="DashStabNailAttack"/>.
    /// </summary>
    /// <param name="gameObj"></param>
    /// <returns></returns>
    protected NailAttackBase? GetNailAttackBaseComponentFromObject(GameObject gameObj) {
        if (gameObj == null) {
            return null;
        }

        var dashStabNailAttack = gameObj.GetComponent<DashStabNailAttack>();
        if (dashStabNailAttack != null) {
            return dashStabNailAttack;
        }

        return gameObj.GetComponent<NailSlash>();
    }

    /// <summary>
    /// Play the nail slash travel animation that is used for the movement of the nail slash when having the Shaman
    /// crest equipped. This is a coroutine that mimics a lot of the functionality of the NailSlashTravel class, but
    /// leaves out recoil and other player impacting behaviour.
    /// </summary>
    /// <param name="slashObj">The base slash object that should have the NailSlashTravel component.</param>
    /// <param name="longclaw">Whether Longclaw is equipped and thus the Nail Slash should travel further.</param>
    /// <param name="slashParent">The slash parent, so we can destroy it later. Or null, if the caller does.</param>
    /// <param name="heroVelocity">(coop, 0.7.2) The velocity of the player's hero as it slashed.</param>
    public static void PlayNailSlashTravel(
        GameObject slashObj, bool longclaw, GameObject? slashParent = null, Vector2 heroVelocity = default
    ) {
        MonoBehaviourUtil.Instance.StartCoroutine(Play());
        return;

        IEnumerator Play() {
            var travelComp = slashObj.GetComponent<NailSlashTravel>();

            // Remove the callback from the DamageEnemies class, because it causes errors for remote player attacks
            // (coop, 0.7.2) the travel's own damager: the needle strike's is on a child, so this threw and it stood still
            if (travelComp.damager) travelComp.damager.HitResponded -= travelComp.OnDamaged;

            travelComp.hasStarted = true;

            if (travelComp.particles) {
                travelComp.particles.Play(true);
            }

            yield return null;

            var transform = travelComp.transform;
            var worldPos = (Vector2) transform.position;

            if (travelComp.distanceFiller) {
                travelComp.distanceFiller.gameObject.SetActive(true);
            }

            travelComp.SetThunkerActive(true);

            for (var elapsed = 0f; elapsed < travelComp.travelDuration; elapsed += Time.deltaTime) {
                travelComp.elapsedT = elapsed / travelComp.travelDuration;

                // setPosition action in NailSlashTravel.cs
                var self = travelComp.travelDistance.MultiplyElements(
                    new Vector2(Mathf.Sign(transform.lossyScale.x), 1f)
                );
                if (longclaw) {
                    self = self.MultiplyElements(Gameplay.LongNeedleMultiplier);
                }

                var along = self.normalized;
                if (Vector2.Dot(heroVelocity, along) > 0f) {
                    self += heroVelocity.MultiplyElements(along.Abs()) * (0.5f * travelComp.travelDuration);
                }

                var num = travelComp.travelCurve.Evaluate(travelComp.elapsedT);

                transform.SetPosition2D(worldPos + self * num);

                if (travelComp.distanceFiller) {
                    var newXScale = Mathf.Abs(self.x) * num;
                    travelComp.distanceFiller.SetScaleX(newXScale);
                    travelComp.distanceFiller.SetLocalPositionX(newXScale * 0.5f);
                }

                yield return null;
            }

            // (coop, 0.7.2) the needle strike goes with its own picture (DisableAfterTime), 0.3 s after its flight
            if (slashParent == null) yield break;

            // TODO: this is a bit of a hack, but we only want to destroy the slash parent once the particles are done
            while (travelComp.particles && travelComp.particles.isPlaying) {
                yield return new WaitForSeconds(0.5f);
            }

            Object.Destroy(slashParent);
        }
    }

    /// <summary>
    /// Get a property from either the given config group or its override group based on whether the override group
    /// has it defined. This is similar to behaviour in HeroController.
    /// </summary>
    /// <param name="configGroup">The normal config group to get the property from.</param>
    /// <param name="overrideGroup">The override config group to get the property from.</param>
    /// <param name="getPropertyFunc">The function to get the property given either config group.</param>
    /// <typeparam name="T">The type of the property to get.</typeparam>
    /// <returns>A nullable instance of the property.</returns>
    protected static T? GetPropertyFromConfigGroup<T>(
        HeroController.ConfigGroup configGroup,
        HeroController.ConfigGroup? overrideGroup,
        Func<HeroController.ConfigGroup, T?> getPropertyFunc
    ) {
        // If the override group is null, we get the value from the property from the normal group
        if (overrideGroup == null) {
            return getPropertyFunc.Invoke(configGroup);
        }

        // Get the value from the override group to check if it is null or not
        var overrideGroupValue = getPropertyFunc.Invoke(overrideGroup);
        if (overrideGroupValue == null) {
            // It is null, so we get the value from the normal group
            return getPropertyFunc.Invoke(configGroup);
        }

        // It is not null, so we return it
        return overrideGroupValue;
    }

    /// <summary>
    /// Get the NailSlash component in a crest based on the given config group and the name of the game object that has
    /// the NailSlash component.
    /// </summary>
    /// <param name="configGroup">The config group for the crest.</param>
    /// <param name="gameObjectName">The name of the game object that has the component.</param>
    /// <returns>A nullable NailSlash component.</returns>
    private NailSlash? GetNailSlashInCrestObjectFromName(HeroController.ConfigGroup configGroup, string gameObjectName) {
        var nailSlashObj = GetGameObjectInCrestObjectFromName(configGroup, gameObjectName);
        if (nailSlashObj == null) {
            return null;
        }

        return nailSlashObj.GetComponent<NailSlash>();
    }

    /// <summary>
    /// Get the game object in a crest based on the given config group and the name of the game object.
    /// </summary>
    /// <param name="configGroup">The config group for the crest.</param>
    /// <param name="gameObjectName">The name of the game object.</param>
    /// <returns>A nullable game object.</returns>
    private GameObject? GetGameObjectInCrestObjectFromName(HeroController.ConfigGroup configGroup, string gameObjectName) {
        var normalSlash = configGroup.NormalSlash;
        if (normalSlash == null) {
            Logger.Error("NormalSlash in crest config group is null");
            return null;
        }

        var normalSlashObj = normalSlash.gameObject;
        if (normalSlashObj == null) {
            Logger.Error("NormalSlash game object in crest config group is null");
            return null;
        }

        var crestObj = normalSlashObj.transform.parent.gameObject;
        if (crestObj == null) {
            Logger.Error("Crest game object as parent of slash is null");
            return null;
        }

        var gameObjToFind = crestObj.FindGameObjectInChildren(gameObjectName);
        if (gameObjToFind == null) {
            Logger.Error("Game object as child of crest object is null");
            return null;
        }

        return gameObjToFind;
    }

    /// <summary>
    /// Enumeration of slash types.
    /// </summary>
    public enum SlashType {
        Normal,
        NormalAlt,
        Down,
        DownAlt,
        DownSpike,
        Up,
        Wall,
        Dash,
        DashAlt,
        /// <summary>(coop, 0.7.2) From here on the Seafarer's tears on the enemy it hangs on.</summary>
        Tear,
        TearAlt,
        TearUp,
        TearDown,
        TearDash,
    }

    /// <summary>
    /// Enumeration of slash effects.
    /// </summary>
    public enum SlashEffect {
        BeastRageMode,
        Longclaw,
        Flintslate,
        FlintslatePollip,
        /// <summary>(coop, 0.3.21) The hero's clip started again for the same attack: no new slash.</summary>
        Repeat,
        /// <summary>(coop, 0.7.2) The Salt Satchel's salt, alone or with Flintslate's fire or poison.</summary>
        Salt,
        /// <summary>(coop, 0.7.2) The upgraded Seafarer crest's heavy tear.</summary>
        HeavyTear,
        /// <summary>(coop, 0.7.2) Swung while Flea Brew worked (QuickSwing). The eighth: a ninth makes the flags two
        /// bytes, and Play tells a Shaman's velocity by the length after one.</summary>
        Quick,
    }
}
