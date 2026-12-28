using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
#pragma warning disable CS0618
#pragma warning disable CS8600
#pragma warning disable CS8618

namespace SSMP.Game.Client.Entity.Action;

internal static partial class EntityFsmActions {
    #region Translate

    /// <summary>
    /// Builds network data from the FSM action: (coop, 0.7 looks, C9) only a Translate of a particle system that is not
    /// the entity's own body (<see cref="ParticleMoves"/>), or the Cogwork Dancers' drop (DanceDives.Drops).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, Translate action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return target != null &&
               (ParticleMoves.Sends(target.GetComponent<ParticleSystem>() != null, target == action.Fsm.GameObject) ||
                target == action.Fsm.GameObject &&
                SSMP.Game.Client.Entity.Component.DanceDives.Drops(target.name, action.State.Name));
    }

    /// <summary>
    /// Applies network data to the FSM action: the copy's own object moved as the game's DoTranslate moves it, once, or
    /// each frame until the copy's state leaves (its late or fixed update taken as the update).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Translate action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (data == null || target == null) return;
        if (!action.everyFrame) {
            Step();
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Move())
        }.Register();
        return;

        IEnumerator Move() {
            while (target != null) {
                Step();
                yield return null;
            }
        }

        void Step() {
            if (target == null) return;
            var move = action.vector.IsNone ? new Vector3(action.x.Value, action.y.Value, action.z.Value) : action.vector.Value;
            if (!action.x.IsNone) move.x = action.x.Value;
            if (!action.y.IsNone) move.y = action.y.Value;
            if (!action.z.IsNone) move.z = action.z.Value;
            target.transform.Translate(action.perSecond ? move * Time.deltaTime : move, action.space);
        }
    }

    #endregion

    #region SetParticleEmission

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetParticleEmission action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetParticleEmission action) {
        if (action.Fsm == null) {
            return;
        }

        if (action.emission == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var particleSystem = gameObject.GetComponent<ParticleSystem>();
        if (particleSystem == null) {
            return;
        }

#pragma warning disable CS0618
        particleSystem.enableEmission = action.emission.Value;
#pragma warning restore CS0618

        // (coop, 0.7 looks) As the action does when its state ends: back once the scene host's FSM leaves the state
        // (the Savage Beastfly's Pt Charge stayed on for the friend after its first charge, EmissionResets)
        if (EmissionResets.OnExit(action.resetOnExit, action.emission.Value) is not { } back) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => {
                if (particleSystem != null) {
#pragma warning disable CS0618
                    particleSystem.enableEmission = back;
#pragma warning restore CS0618
                }
            }
        }.Register();
    }

    #endregion

    #region SetParticleEmissionRate

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionRate action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionRate action) {
        if (action.gameObject == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var particleSystem = gameObject.GetComponent<ParticleSystem>();
        if (particleSystem == null) {
            return;
        }

        Action();

        if (action.everyFrame) {
            var step = FrameStep.Until(() => particleSystem == null, Action, s => MonoBehaviourUtil.Instance.OnUpdateEvent -= s);
            MonoBehaviourUtil.Instance.OnUpdateEvent += step;

            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= step
            }.Register();
        }

        return;

        void Action() {
#pragma warning disable CS0618
            particleSystem.emissionRate = action.emissionRate.Value;
#pragma warning restore CS0618
        }
    }

    #endregion

    #region SetParticleEmissionSpeed

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionSpeed action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionSpeed action) {
        if (action.gameObject == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var particleSystem = gameObject.GetComponent<ParticleSystem>();
        if (particleSystem == null) {
            return;
        }

        Action();

        if (action.everyFrame) {
            var step = FrameStep.Until(() => particleSystem == null, Action, s => MonoBehaviourUtil.Instance.OnUpdateEvent -= s);
            MonoBehaviourUtil.Instance.OnUpdateEvent += step;

            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= step
            }.Register();
        }

        void Action() {
#pragma warning disable CS0618
            particleSystem.startSpeed = action.emissionSpeed.Value;
#pragma warning restore CS0618
        }
    }

    #endregion

    #region PlayParticleEmitterConditional

    /// <summary>(coop, 0.7.3) Per action, what was last told of it in this entry of its state.</summary>
    private static readonly ConditionalWeakTable<PlayParticleEmitterConditional, StrongBox<bool?>> ToldSwitches = new();

    /// <summary>(coop, 0.7.3) The switch being told to the copies, from the action's OnUpdate.</summary>
    private static (object? Action, bool Plays) _toldSwitch;

    private static MonoMod.RuntimeDetour.Hook? _particleSwitchHook;

    /// <summary>
    /// (coop, 0.7.3) Hooks PlayParticleEmitterConditional's OnUpdate, where it starts and stops its particles. A failed
    /// hook is logged, and the copies show none as before.
    /// </summary>
    private static void HookParticleSwitches() {
        try {
            _particleSwitchHook = new MonoMod.RuntimeDetour.Hook(
                typeof(PlayParticleEmitterConditional).GetMethod(nameof(PlayParticleEmitterConditional.OnUpdate))!,
                (System.Action<System.Action<PlayParticleEmitterConditional>, PlayParticleEmitterConditional>) ((orig, self) => {
                    var emitter = EmitterOf(self);
                    var wasPlaying = emitter != null && emitter.isPlaying;
                    orig(self);
                    if (emitter == null) return;
                    var told = ToldSwitches.GetOrCreateValue(self);
                    if (ParticleSwitches.Told(wasPlaying, self.conditionalBool.Value, told.Value) is not { } plays) return;
                    told.Value = plays;
                    _toldSwitch = (self, plays);
                    try {
                        FsmActionHooks.Tell(self);
                    } finally {
                        _toldSwitch = default;
                    }
                }));
        } catch (System.Exception e) {
            Logger.Error($"Could not hook PlayParticleEmitterConditional, copies show none of its particles:\n{e}");
        }
    }

    private static ParticleSystem? EmitterOf(PlayParticleEmitterConditional action) {
        var target = action.Fsm?.GetOwnerDefaultTarget(action.gameObject);
        return target != null ? target.GetComponent<ParticleSystem>() : null;
    }

    /// <summary>
    /// (coop, 0.7.3) The action of the state that puts these particles somewhere every frame: the Huge Gull's nest dust, on
    /// the floor its state's ray finds under her (OnFloor). None: they ride the body, which the copies follow.
    /// </summary>
    private static SetPosition2D? PutBy(PlayParticleEmitterConditional action, GameObject emitter) {
        foreach (var other in action.State.Actions) {
            if (other is SetPosition2D { EveryFrame: true } put && action.Fsm.GetOwnerDefaultTarget(put.GameObject) == emitter) {
                return put;
            }
        }

        return null;
    }

    /// <summary>
    /// (coop, 0.7.3) Where the state's own ray finds the floor from the copy's body now, as the scene host's state does
    /// every frame, with 2 units more reach: the copy is a moment behind, so higher as she comes down (a nose slash's first
    /// dust hung 1.8 units over the nest). Null: no floor in reach, so they stay where they were. It
    /// takes no second action: the static constructor reads such a method as one that gets or applies network data.
    /// </summary>
    private static Vector2? OnFloor(PlayParticleEmitterConditional action, HutongGames.PlayMaker.FsmVector2 at) {
        Vector2? floor = null;
        foreach (var other in action.State.Actions) {
            if (other is RayCast2dV2 ray && ray.storeHitPoint.Name == at.Name) {
                var from = action.Fsm.GetOwnerDefaultTarget(ray.fromGameObject);
                if (from == null) return null;
                var hit = Helper.Raycast2D(from.transform.position, ray.direction.Value, ray.distance.Value + 2f,
                    HutongGames.PlayMaker.ActionHelpers.LayerArrayToLayerMask(ray.layerMask, ray.invertMask.Value));
                if (hit.collider == null) return null;
                floor = hit.point;
            } else if (other is Vector2Add add && floor != null && add.vector2Variable.Name == at.Name) {
                floor += add.addVector.Value;
            }
        }

        return floor;
    }

    /// <summary>
    /// (coop, 0.7.3) Builds network data from the FSM action: a switch told from its OnUpdate; its OnEnter plays nothing
    /// and starts the entry's count anew.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterConditional action) {
        if (_toldSwitch.Action != action) {
            ToldSwitches.GetOrCreateValue(action).Value = null;
            return false;
        }

        data.Packet.Write(_toldSwitch.Plays);
        return true;
    }

    /// <summary>
    /// (coop, 0.7.3) Applies network data to the FSM action: the copy's particles start or stop with the scene host's, and
    /// stop with its state if the action does. Ones the state puts on the floor stay on it under the copy's body.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterConditional action) {
        if (data == null) return;
        var plays = data.Packet.ReadBool();
        var emitter = EmitterOf(action);
        if (emitter == null) return;
        if (!plays) {
            emitter.Stop();
            return;
        }

        UnityEngine.Coroutine? held = null;
        if (PutBy(action, emitter.gameObject) is { } put) {
            Put();
            held = MonoBehaviourUtil.Instance.StartCoroutine(Hold());

            void Put() {
                if (OnFloor(action, put.Vector) is { } floor) {
                    emitter.transform.position = new Vector3(floor.x, floor.y, emitter.transform.position.z);
                }
            }

            IEnumerator Hold() {
                while (emitter != null) {
                    Put();
                    yield return null;
                }
            }
        }

        emitter.Play();
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = held,
            ExitAction = () => {
                if (action.stopOnExit && emitter != null) emitter.Stop();
            }
        }.Register();
    }

    #endregion

    #region PlayParticleEmitter

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitter action) {
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: played as the game plays it, again over a burst whose particles still
    /// live (the copy played only when the system had none left, so the friend's game skipped every second burst of the
    /// Phantom's dragoon dust and showed the last one's dark tail); a start-up state's (no data) only when not playing.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitter action) {
        if (action.emit == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var particleSystem = gameObject.GetComponent<ParticleSystem>();
        if (particleSystem == null) {
            return;
        }

        if (action.emit.Value > 0) {
            particleSystem.Emit(action.emit.Value);
            return;
        }

        if (data == null || !PlaysAgain()) {
            if (!particleSystem.isPlaying) {
                particleSystem.Play();
            }

            return;
        }

        if (action.resetIfPlaying && particleSystem.isPlaying) {
            particleSystem.Stop();
        }

        // a system's duration can be set only while it is still
        if (!particleSystem.isPlaying && TrailedDust.Lasts(gameObject.name, action.Fsm.GameObject.name) is { } lasts) {
            var main = particleSystem.main;
            main.duration = lasts;
        }

        particleSystem.Play();
    }

    /// <summary>Whether a copied particle play plays again over living particles, as the game's action does.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool PlaysAgain() => true;

    #endregion

    #region PlayParticleEmitterInState

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterInState action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterInState action) {
        if (action.gameObject == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var particleSystem = gameObject.GetComponent<ParticleSystem>();
        if (particleSystem == null) {
            return;
        }

        particleSystem.Play();
        // (coop, 0.7 hits) print only, NOTES 1823; off unless CoopQA's offprobe starts it
        if (OffProbe.On) OffProbe.Watch(gameObject, $"SSMP's particle replay of {action.Fsm.GameObject?.name}/{action.Fsm.Name}/{action.State.Name}");

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Emitter = particleSystem,
            ExitAction = () => {
                if (particleSystem.isPlaying) {
                    particleSystem.Stop();
                }
            }
        }.Register();
    }

    #endregion

    /// <summary>
    /// (coop) A copy that learns the scene host's FSM is in stateName starts that state's in-state particles that are not
    /// playing, as the scene host's PlayParticleEmitterInState did on entering it (LateEffects): a copy made after that
    /// never got the play. Stopped on the state's exit, as a copied one is.
    /// </summary>
    internal static void PlayLateEffects(HutongGames.PlayMaker.Fsm fsm, string stateName) {
        var state = fsm.GetState(stateName);
        if (state == null || fsm.GameObject == null || !fsm.GameObject.activeInHierarchy) return;
        foreach (var action in state.Actions) {
            if (action is not PlayParticleEmitterInState inState || inState.gameObject == null) continue;
            var target = fsm.GetOwnerDefaultTarget(inState.gameObject);
            var particles = target != null ? target.GetComponent<ParticleSystem>() : null;
            if (!LateEffects.Needed(particles != null, particles != null && particles.isPlaying)) continue;

            particles!.Play();
            new ActionInState {
                Fsm = fsm,
                StateName = stateName,
                Emitter = particles,
                ExitAction = () => {
                    if (particles.isPlaying) particles.Stop();
                }
            }.Register();
        }
    }

    #region StopParticleEmitter

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopParticleEmitter action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopParticleEmitter action) {
        if (action.gameObject == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var particleSystem = gameObject.GetComponent<ParticleSystem>();
        if (particleSystem == null) {
            return;
        }

        if (particleSystem.isPlaying) {
            particleSystem.Stop();
        }
    }

    #endregion

    #region PlayParticleEmitterChildren

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterChildren action) {
        data.Packet.Write(Component.BulletVolleys.SeedOf(action)); // (coop, 0.7.3) the Blue Whale's bullets; 0 for others
        return true;
    }

    /// <summary>Applies network data to the FSM action: plays the particle systems of the object's children.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayParticleEmitterChildren action) {
        var seed = data.Packet.ReadInt();
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        if (seed != 0) Component.BulletVolleys.Give(gameObject, seed);

        var particleSystems = new List<ParticleSystem>();
        foreach (Transform child in gameObject.transform) {
            var particleSystem = child.GetComponent<ParticleSystem>();
            if (particleSystem == null) {
                continue;
            }

            particleSystem.Play();
            if (action.resetTimeIfPlaying) {
                particleSystem.time = 0f;
            }

            particleSystems.Add(particleSystem);
        }

        if (!action.stopOnStateExit) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => {
                foreach (var particleSystem in particleSystems) {
                    if (particleSystem != null) {
                        particleSystem.Stop();
                    }
                }
            }
        }.Register();
    }

    #endregion

    #region SetParticleEmissionTemp

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionTemp action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the emission set for its time, and back once that has passed or the
    /// scene host's FSM leaves the state, whichever comes first.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionTemp action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        var particles = target != null ? target.GetComponent<ParticleSystem>() : null;
        if (particles == null) {
            return;
        }

        var on = action.emission.Value;
        var ended = false;
        SetEmission(on);
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Restore()),
            ExitAction = () => {
                if (!ended) {
                    SetEmission(!on);
                }
            }
        }.Register();
        return;

        IEnumerator Restore() {
            yield return new WaitForSeconds(action.time.Value);

            ended = true;
            SetEmission(!on);
        }

        void SetEmission(bool enabled) {
            if (particles != null) {
                var emission = particles.emission;
                emission.enabled = enabled;
            }
        }
    }

    #endregion

    #region StopParticleEmittersInChildren

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopParticleEmittersInChildren action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopParticleEmittersInChildren action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        foreach (var particleSystem in gameObject.GetComponentsInChildren<ParticleSystem>()) {
            if (particleSystem.isPlaying) {
                particleSystem.Stop();
            }
        }
    }

    #endregion

    #region SetParticleEmissionChildren

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionChildren action) {
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: emission on or off for every particle system under the object, once
    /// (the action can repeat it every frame).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetParticleEmissionChildren action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.Target);
        if (gameObject == null) {
            return;
        }

        var particleSystems = gameObject.GetComponentsInChildren<ParticleSystem>(true);
        SetEmission(action.SetEmission.Value);

        if (action.stopOnExit) {
            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                ExitAction = () => SetEmission(false)
            }.Register();
        }

        void SetEmission(bool enabled) {
            foreach (var particleSystem in particleSystems) {
                if (particleSystem != null) {
                    var emission = particleSystem.emission;
                    emission.enabled = enabled;
                }
            }
        }
    }

    #endregion

    #region SetMeshRenderer

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetMeshRenderer action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetMeshRenderer action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var meshRenderer = gameObject.GetComponent<MeshRenderer>();
        if (meshRenderer == null) {
            return;
        }

        meshRenderer.enabled = action.active.Value;
    }

    #endregion

    #region Tk2dSpriteSetColor

    /// <summary>
    /// Builds network data from the FSM action: the colour the scene host's sprite is set to. Not an every-frame set
    /// of a variable: it follows what another action does to the variable (the Dock guards' bomb blackening eases it
    /// back to white with EaseColor, which is not copied), and sent once its first value stayed on the copy for good.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dSpriteSetColor action) {
        if (action.everyframe && action.color.UseVariable && LeavesEasedColours()) {
            return false;
        }

        WriteColor(data, action.color.Value);
        return true;
    }

    /// <summary>Whether an every-frame set of a colour variable is left out (the copy keeps its own colour).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool LeavesEasedColours() => true;

    /// <summary>
    /// Applies network data to the FSM action: the copy's sprite gets the scene host's colour, once (an every-frame set
    /// is not held: the next state's colour can come before the state change, and a held one would paint over it). A
    /// summoned enemy waits black and turns to its colours as it comes in (the Savage Beastfly's Bone Spitters in the
    /// Far Fields): uncopied, the friend saw it fight as a black shape (6,243 such actions in the room dumps).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dSpriteSetColor action) {
        // a start-up state's action comes with no data (EntityInitializer, also when this game becomes the scene host):
        // skipped, so a summon already fighting is not painted with its dormant black
        if (data == null) {
            return;
        }

        var color = ReadColor(data);
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        var sprite = gameObject == null ? null : gameObject.GetComponent<tk2dBaseSprite>();
        if (sprite == null) {
            return;
        }

        EndTween(sprite);
        sprite.color = color;
    }

    #endregion

    #region Tk2dSpriteTweenColor

    /// <summary>Builds network data from the FSM action: the colour the scene host's sprite turns to.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dSpriteTweenColor action) {
        WriteColor(data, action.color.Value);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the copy's sprite turns from its colour to the scene host's over the
    /// action's time, and has it once the state ends, as the game's (4,909 such actions in the room dumps).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dSpriteTweenColor action) {
        // a start-up state's action comes with no data: skipped, as the set's
        if (data == null) {
            return;
        }

        var color = ReadColor(data);
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        var sprite = gameObject == null ? null : gameObject.GetComponent<tk2dBaseSprite>();
        if (sprite == null) {
            return;
        }

        EndTween(sprite);
        var duration = action.duration.Value;
        if (duration <= 0f) {
            // the game's tween of no time sets the colour at once (a coroutine would end inside StartCoroutine)
            sprite.color = color;
            return;
        }

        var routine = MonoBehaviourUtil.Instance.StartCoroutine(Tween(sprite.color));
        Tweens[sprite] = (routine, color);
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            // its own tween only: a later state's tween on this sprite can have started before this state's exit came
            ExitAction = () => EndTween(sprite, routine)
        }.Register();
        return;

        IEnumerator Tween(Color start) {
            for (var elapsed = 0f; elapsed <= duration; elapsed += Time.deltaTime) {
                if (sprite == null) {
                    Tweens.Remove(sprite!); // destroyed: Unity null, the same key
                    yield break;
                }

                sprite.color = Color.Lerp(start, color, elapsed / duration);
                yield return null;
            }

            Tweens.Remove(sprite);
            if (sprite != null) {
                sprite.color = color;
            }
        }
    }

    /// <summary>The copied colour tweens still running, by sprite, with the colour each ends at.</summary>
    private static readonly Dictionary<tk2dBaseSprite, (Coroutine Routine, Color Color)> Tweens = new();

    /// <summary>
    /// A copied colour tween on this sprite still running (that one only, if given) ends now, at its colour.
    /// </summary>
    private static void EndTween(tk2dBaseSprite sprite, Coroutine? only = null) {
        if (!Tweens.TryGetValue(sprite, out var tween) || only != null && tween.Routine != only) {
            return;
        }

        Tweens.Remove(sprite);
        if (tween.Routine != null) {
            MonoBehaviourUtil.Instance.StopCoroutine(tween.Routine);
        }

        if (sprite != null) {
            sprite.color = tween.Color;
        }
    }

    private static void WriteColor(EntityNetworkData data, Color color) {
        data.Packet.Write(color.r);
        data.Packet.Write(color.g);
        data.Packet.Write(color.b);
        data.Packet.Write(color.a);
    }

    private static Color ReadColor(EntityNetworkData data) =>
        new(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());

    #endregion

    #region ActivateGameObject

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ActivateGameObject action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            return false;
        }

        // (coop, 0.4 enemies) a switch-on of a hurt box: the body's place and facing now (BlastSettle)
        var body = action.Fsm.GameObject;
        var flag = BlastSettle.Flag(action.activate.Value && body != null,
            body != null && action.activate.Value && HasHurtBox(gameObject),
            body != null ? body.transform.lossyScale.x : 1f);
        // (coop, 0.7 hits) whether its object came on fresh here (SwitchSkip: not fresh is already on)
        flag = BlastSettle.WithFresh(flag, action.activate.Value && !WasOn(action));
        // (coop, 0.7.3) the side its own random flip gave it as it came on (BlastSettle.RolledRight)
        flag = BlastSettle.WithRoll(flag, action.activate.Value && FlipFollow.Takes() &&
                                          gameObject.GetComponent<RandomlyFlipScale>() != null, gameObject.transform.localScale.x);
        flag = BlastSettle.WithValue(flag, action.activate.Value);
        data.Packet.Write(flag);
        if (BlastSettle.HasPlace(flag)) {
            var place = body!.transform.position;
            data.Packet.Write(place.x);
            data.Packet.Write(place.y);
        }

        return true;
    }

    /// <summary>(coop, 0.4 enemies) Whether each object an activation switched on has a hurt box in it, found once per
    /// object (held weakly, so a room's objects go with it).</summary>
    private static readonly ConditionalWeakTable<GameObject, object> HurtBoxes = new();

    private static bool HasHurtBox(GameObject gameObject) {
        if (HurtBoxes.TryGetValue(gameObject, out var known)) return (bool) known;
        var has = gameObject.GetComponentInChildren<DamageHero>(true) != null;
        HurtBoxes.Add(gameObject, has);
        return has;
    }

    /// <summary>(coop, 0.7 hits) Whether an object's tree holds a collider or a hurt box, found once per object
    /// (SwitchSkip).</summary>
    private static readonly ConditionalWeakTable<GameObject, object> Boxes = new();

    private static bool HoldsBox(GameObject gameObject) {
        if (Boxes.TryGetValue(gameObject, out var known)) return (bool) known;
        var has = gameObject.GetComponentInChildren<Collider2D>(true) != null || HasHurtBox(gameObject);
        Boxes.Add(gameObject, has);
        return has;
    }

    /// <summary>(coop, 0.7 hits) The last switch-on entered in this game and whether its object was on before it ran
    /// (the hook notes it before the action, the send reads it after).</summary>
    private static ActivateGameObject? _notedAction;

    private static bool _notedWasOn;

    internal static void NoteWasOn(ActivateGameObject action) {
        var target = action.activate.Value ? action.Fsm.GetOwnerDefaultTarget(action.gameObject) : null;
        (_notedAction, _notedWasOn) = (action, target != null && target.activeSelf);
    }

    /// <summary>Whether the switch-on's object was on before it ran; one not noted counts as off (fresh: the copy comes
    /// on, as before the skip): a switch-on's own OnEnter can enter another switch-on before the send, which takes the
    /// one slot (NOTES 2150).</summary>
    private static bool WasOn(ActivateGameObject action) => ReferenceEquals(_notedAction, action) && _notedWasOn;

    /// <summary>(coop, 0.4 enemies) Settles so far in this game (print only: the proof runs read them).</summary>
    private static int _settles;

    /// <summary>(coop, 0.4 enemies) The copy's body posed at the scene host's place and facing at his activation only
    /// while the object is switched on (BlastSettle), then put back as its own updates left it. A switched-on object
    /// that keeps its world place (DeactivateAfterDelay's stayInPlace: the Thrower's Explosion) is held where it came on,
    /// as its own Update holds it from the next frame.</summary>
    private static void PosedSwitch(GameObject body, GameObject target, float x, float y, float sign, System.Action switchOn) {
        var transform = body.transform;
        var scale = transform.localScale;
        var turned = (transform.lossyScale.x < 0 ? -1f : 1f) != sign;
        (Vector3 place, Vector3 scale) own = (transform.position, scale);
        (Vector3 place, Vector3 scale) sent = (new Vector3(x, y, own.place.z),
            turned ? new Vector3(-scale.x, scale.y, scale.z) : scale);
        var wasOn = target.activeInHierarchy;  // on already: no OnEnable, it keeps the place it had
        var cameOn = Vector3.zero;
        BlastSettle.PosedFor(own, sent, pose => {
            transform.position = pose.place;
            transform.localScale = pose.scale;
        }, () => {
            switchOn();
            cameOn = target.transform.position;
        });
        if (!wasOn && target.activeInHierarchy && target.TryGetComponent<DeactivateAfterDelay>(out var delay) && delay.stayInPlace) {
            target.transform.position = cameOn;
        }

        // print only (the proof runs read them)
        Logger.Info($"(coop) settled {body.name} for {target.name}: settle {++_settles}, " +
                    $"snap {(own.place - sent.place).magnitude:F2}" + (turned ? ", turned" : "") + $", frame {Time.frameCount}");
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, ActivateGameObject action) {
        // (coop, 0.4 enemies) read first: written with every replay sent (BlastSettle)
        var flag = data == null ? BlastSettle.NoPlace : data.Packet.ReadByte();
        float x = 0f, y = 0f;
        if (BlastSettle.HasPlace(flag)) {
            x = data!.Packet.ReadFloat();
            y = data.Packet.ReadFloat();
        }

        // (coop, 0.7.3) the scene host's way: the copy's own variable may not have come yet (BlastSettle.SwitchedOff)
        var on = data == null ? action.activate.Value : BlastSettle.On(flag, action.activate.Value);

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        void SetActiveRecursively(GameObject go, bool state) {
            go.SetActive(state);

            foreach (UnityEngine.Component component in go.transform) {
                SetActiveRecursively(component.gameObject, state);
            }
        }

        void SwitchOn() {
            // (coop, 0.7.3) the scene host's side before it comes on, and no roll of its own: the kelp hulk's three
            // explosions came up mirrored in about half his stomps (NOTES 3728)
            if (BlastSettle.Roll(flag) is var side && side != 0f && gameObject.TryGetComponent<RandomlyFlipScale>(out var flip)) {
                flip.enabled = false;
                var scale = gameObject.transform.localScale;
                gameObject.transform.localScale = new Vector3(FlipFollow.Took(scale.x, side), scale.y, scale.z);
            }

            var comesOn = data != null && on && !gameObject.activeSelf;
            Component.SelfOffWatch.BySsmp(() => {
                if (action.recursive.Value) {
                    SetActiveRecursively(gameObject, on);
                } else {
                    gameObject.SetActive(on);
                }
            });
            if (comesOn && HasHurtBox(gameObject)) Component.DamageHeroComponent.ShownByReplay(gameObject);

            // (coop, 0.7 hits) print only, NOTES 1823
            if (OffProbe.On) {
                var who = $"SSMP's replay of {action.Fsm.GameObject?.name}/{action.Fsm.Name}/{action.State.Name}";
                OffProbe.Switched(gameObject, gameObject.activeSelf, who);
                if (on) OffProbe.Watch(gameObject, who);
            }
        }

        var body = action.Fsm.GameObject;
        // (coop, 0.7 hits) print only, NOTES 2040: the action replay turning a copy's object on
        if (on && !gameObject.activeSelf) {
            Component.TurnOnPrint.Line($"action replay of {action.Fsm.Name}/{action.State.Name}", gameObject);
        }

        RunEarlyResets(action.Fsm, action.State.Name, gameObject);
        // (coop, 0.7 hits) the host's object already on, the copy's just off by itself: it stays off (SwitchSkip)
        var watch = on && HoldsBox(gameObject)
            ? gameObject.GetComponent<Component.SelfOffWatch>() ?? gameObject.AddComponent<Component.SelfOffWatch>()
            : null;
        var sinceOwnOff = watch != null ? SwitchSkip.Since(watch.OwnOffAt, Time.unscaledTime) : float.PositiveInfinity;
        if (data != null && StaleSwitches.Skips(StaleSwitches.WaitedS, on, action.resetOnExit,
                HasHurtBox(gameObject), gameObject.activeSelf)) {
            // (coop, 0.7 hits) a self-ending attack's switch-on out of a freeze's backlog: the host's has run (StaleSwitches)
            Logger.Info($"(coop) stale switch-on of {gameObject.name} for {action.Fsm.GameObject?.name}/{action.Fsm.Name}/" +
                        $"{action.State.Name} left out: its packet waited {StaleSwitches.WaitedS:0.000} s, frame {Time.frameCount}");
            return;
        }

        if (data != null && SwitchSkip.Skips(on && !BlastSettle.Fresh(flag), gameObject.activeSelf,
                sinceOwnOff)) {
            // print only (the proof sweep reads them)
            Logger.Info($"(coop) skipped switch-on of {gameObject.name} for {action.Fsm.GameObject?.name}/" +
                        $"{action.Fsm.Name}/{action.State.Name}: its own off {sinceOwnOff:0.000} s before, frame {Time.frameCount}");
        } else if (BlastSettle.HasPlace(flag) && body != null) {
            PosedSwitch(body, gameObject, x, y, BlastSettle.Sign(flag), SwitchOn);
        } else {
            SwitchOn();
        }

        // (coop, 0.7 hits) a box shown before its replay takes this as the replay's arrival (SwitchOnWait)
        if (data != null && on && gameObject.activeSelf) SwitchOnWait.NoteArrival(gameObject.GetInstanceID());

        // As the action does when its state ends: the object goes back once the scene host's FSM leaves the state
        // (the Vampire Gnat's Slash Terrain Detector stayed on for the friend after its first dive)
        if (action.resetOnExit) {
            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                Target = gameObject,
                ExitAction = () => {
                    if (gameObject == null) {
                        return;
                    }

                    Component.SelfOffWatch.BySsmp(() => {
                        if (action.recursive.Value) {
                            SetActiveRecursively(gameObject, !on);
                        } else {
                            gameObject.SetActive(!on);
                        }
                    });

                    // (coop, 0.7 hits) print only, NOTES 1823
                    if (OffProbe.On) OffProbe.Switched(gameObject, gameObject.activeSelf,
                        $"SSMP's reset on exit of {action.Fsm.GameObject?.name}/{action.Fsm.Name}/{action.State.Name}");
                }
            }.Register();
        }
    }

    #endregion

    #region ActivateGameObjectDelay

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ActivateGameObjectDelay action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return gameObject != null && !IsObjectInRegistry(gameObject);
    }

    /// <summary>
    /// Applies network data to the FSM action: the object is switched after the action's delay, and put back as it was
    /// once the scene host's FSM leaves the state if the action resets on exit (the Vampire Gnat's slashes in its dives).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ActivateGameObjectDelay action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var switched = false;
        var initial = gameObject.activeSelf;
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Switch()),
            ExitAction = () => {
                if (switched && action.resetOnExit && gameObject != null) {
                    gameObject.SetActive(initial);
                    // (coop, 0.7 hits) print only, NOTES 1823
                    if (OffProbe.On) OffProbe.Switched(gameObject, gameObject.activeSelf,
                        $"SSMP's delayed reset of {action.Fsm.GameObject?.name}/{action.Fsm.Name}/{action.State.Name}");
                }
            }
        }.Register();
        return;

        IEnumerator Switch() {
            if (action.delay.Value > 0f) {
                yield return new WaitForSeconds(action.delay.Value);
            }

            // (coop) the object may be gone by now (destroyed in the wait): then nothing switches
            switched = DelayedSwitch.Run(gameObject, go => go != null, go => go.activeSelf, (go, on) => go.SetActive(on),
                action.activate.Value, out var before);
            if (switched) initial = before;
            // (coop, 0.7 hits) print only, NOTES 1823
            if (OffProbe.On && switched && gameObject != null) {
                var who = $"SSMP's delayed replay of {action.Fsm.GameObject?.name}/{action.Fsm.Name}/{action.State.Name}";
                OffProbe.Switched(gameObject, gameObject.activeSelf, who);
                if (action.activate.Value) OffProbe.Watch(gameObject, who);
            }
        }
    }

    #endregion

    #region Tk2dPlayAnimation

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dPlayAnimation action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        return !IsObjectInRegistry(gameObject);
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dPlayAnimation action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var animator = gameObject.GetComponent<tk2dSpriteAnimator>();
        if (animator == null) {
            return;
        }

        animator.Play(action.clipName.Value);
    }

    #endregion

    #region Tk2dPlayAnimationDelay

    /// <summary>(coop, 0.7 hits) The delayed play being told to the copies, from its DoPlayAnimation.</summary>
    private static object? _toldDelayedPlay;

    private static MonoMod.RuntimeDetour.Hook? _delayedPlayHook;

    /// <summary>
    /// (coop, 0.7 hits) Hooks Tk2dPlayAnimationDelay's play (its private DoPlayAnimation, once its delay is out), so the
    /// scene host's game tells the copies then. Told at its OnEnter, a copy waiting out the delay itself played the
    /// clip after the host's had left the state: the Cogwork Dancers' Jump v2 and Dash v2 Idle Anim, a one-frame body
    /// box mid-air in the friend's game. A failed hook is logged, and the copies miss the play as before.
    /// </summary>
    private static void HookDelayedPlays() {
        try {
            _delayedPlayHook = new MonoMod.RuntimeDetour.Hook(
                typeof(Tk2dPlayAnimationDelay).GetMethod("DoPlayAnimation",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!,
                (System.Action<System.Action<Tk2dPlayAnimationDelay>, Tk2dPlayAnimationDelay>) ((orig, self) => {
                    orig(self);
                    _toldDelayedPlay = self;
                    try {
                        FsmActionHooks.Tell(self);
                    } finally {
                        _toldDelayedPlay = null;
                    }
                }));
        } catch (System.Exception e) {
            Logger.Error($"Could not hook Tk2dPlayAnimationDelay's play, copies miss it:\n{e}");
        }
    }

    /// <summary>(coop, 0.7 hits) Builds network data from the FSM action: only when its play is told (not its OnEnter),
    /// and never for a hero (Lace's Look Up in Song_05 and Song_20 plays Hornet's LookUp; each game's hero is its own).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dPlayAnimationDelay action) {
        if (_toldDelayedPlay != action) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return gameObject != null && !IsObjectInRegistry(gameObject) && !IsHero(gameObject);
    }

    /// <summary>
    /// (coop, 0.7 hits) Applies network data to the FSM action: the clip plays as the scene host's played it (the
    /// Fourth Chorus's Swipe L and R: her bottom right hand's Hand Still 1.5 s in, which the friend's game never played).
    /// A start-up state's action comes with no data: nothing plays.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, Tk2dPlayAnimationDelay action) {
        if (data == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject != null && !IsHero(gameObject) && gameObject.GetComponent<tk2dSpriteAnimator>() is { } animator) {
            animator.Play(action.clipName.Value);
        }
    }

    #endregion

    #region Tk2dPlayFrame

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dPlayFrame action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        return !IsObjectInRegistry(gameObject);
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dPlayFrame action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var animator = gameObject.GetComponent<tk2dSpriteAnimator>();
        if (animator == null) {
            return;
        }

        animator.PlayFromFrame(action.frame.Value);
    }

    #endregion

    #region Tk2dPlayAnimationWithEvents

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dPlayAnimationWithEvents action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        return !IsObjectInRegistry(gameObject);
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dPlayAnimationWithEvents action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var animator = gameObject.GetComponent<tk2dSpriteAnimator>();
        if (animator == null) {
            return;
        }

        animator.Play(action.clipName.Value);
    }

    #endregion

    #region SpawnBlood

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SpawnBlood action) {
        // if (GlobalPref.Instance == null) {
        //     return false;
        // }
        //
        // data.Packet.Write((short) action.spawnMin.Value);
        // data.Packet.Write((short) action.spawnMax.Value);
        //
        // data.Packet.Write(action.speedMin.Value);
        // data.Packet.Write(action.speedMax.Value);
        // data.Packet.Write(action.angleMin.Value);
        // data.Packet.Write(action.angleMax.Value);
        //
        // return true;
        return false;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SpawnBlood action) {
        // var spawnMin = data.Packet.ReadShort();
        // var spawnMax = data.Packet.ReadShort();
        //
        // var speedMin = data.Packet.ReadFloat();
        // var speedMax = data.Packet.ReadFloat();
        //
        // var angleMin = data.Packet.ReadFloat();
        // var angleMax = data.Packet.ReadFloat();
        //
        // var position = action.position.Value;
        // if (action.spawnPoint.Value != null) {
        //     position += action.spawnPoint.Value.transform.position;
        // }
        //
        // GlobalPrefabDefaults.Instance.SpawnBlood(
        //     position,
        //     spawnMin,
        //     spawnMax,
        //     speedMin,
        //     speedMax,
        //     angleMin,
        //     angleMax,
        //     action.colorOverride.IsNone ? new Color?() : action.colorOverride.Value
        // );
    }

    #endregion

    #region SpawnBloodTime

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SpawnBloodTime action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SpawnBloodTime action) {
        // var position = action.position.Value;
        // if (action.spawnPoint.Value != null) {
        //     position += action.spawnPoint.Value.transform.position;
        // }
        //
        // var spawnMin = (short) action.spawnMin.Value;
        // var spawnMax = (short) action.spawnMax.Value;
        //
        // var speedMin = action.speedMin.Value;
        // var speedMax = action.speedMax.Value;
        //
        // var angleMin = action.angleMin.Value;
        // var angleMax = action.angleMax.Value;
        //
        // var color = action.colorOverride.IsNone ? new Color?() : action.colorOverride.Value;
        //
        // var coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Behaviour());
        //
        // new ActionInState {
        //     Fsm = action.Fsm,
        //     StateName = action.State.Name,
        //     Coroutine = coroutine
        // }.Register();
        //
        // IEnumerator Behaviour() {
        //     while (true) {
        //         yield return new WaitForSeconds(action.delay.Value);
        //
        //         if (GlobalPrefabDefaults.Instance == null) {
        //             break;
        //         }
        //
        //         GlobalPrefabDefaults.Instance.SpawnBlood(
        //             position,
        //             spawnMin,
        //             spawnMax,
        //             speedMin,
        //             speedMax,
        //             angleMin,
        //             angleMax,
        //             color
        //         );
        //     }
        // }
    }

    #endregion

    #region SetSpriteRenderer

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetSpriteRenderer action) {
        return action.gameObject != null;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetSpriteRenderer action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var spriteRenderer = gameObject.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) {
            spriteRenderer.enabled = action.active.Value;
        }
    }

    #endregion

    #region SetAnimatorTrigger

    /// <summary>
    /// Builds network data from the FSM action: the trigger, then (coop, 0.7 hits) the state of the host's Animator the
    /// trigger acts from (the state it is going to when in a transition) and how far in, or 0 with no Animator.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetAnimatorTrigger action) {
        data.Packet.Write(action.trigger.Value);
        var animator = GetAnimator(action.Fsm, action.gameObject);
        var state = animator != null && animator.isActiveAndEnabled ? FromState(animator) : default;
        data.Packet.Write(animator != null && animator.isActiveAndEnabled ? state.fullPathHash : 0);
        data.Packet.Write(state.normalizedTime);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: (coop, 0.7 hits) a copy's Animator settled in another state than the one
    /// the host's trigger acted from is put on that state first (AlignAnimator), then the trigger is set.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetAnimatorTrigger action) {
        var trigger = data.Packet.ReadString();
        var hostState = data.Packet.ReadInt();
        var hostTime = data.Packet.ReadFloat();
        var animator = GetAnimator(action.Fsm, action.gameObject);
        if (animator != null) {
            AlignAnimator(animator, hostState, hostTime);
            animator.SetTrigger(trigger);
            TriggeredFrame[animator.GetInstanceID()] = UnityEngine.Time.frameCount;
        }
    }

    /// <summary>The frame each copy Animator was last given a copied trigger, by its instance id.</summary>
    private static readonly System.Collections.Generic.Dictionary<int, int> TriggeredFrame = new();

    /// <summary>The state an Animator's trigger acts from on layer 0: the state a transition goes to, else its own.</summary>
    private static AnimatorStateInfo FromState(Animator animator) =>
        animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);

    /// <summary>
    /// (coop, 0.7 hits) The copy's Animator put on the host's state (layer 0, that far in) when the state its trigger would
    /// act from (FromState: the one a transition goes to) is another:
    /// the Fourth Chorus's short Sing (a Needolin let go as she takes Sing Antic) skips Sing's roar, so the host's Animator
    /// stays in Roar Antic and her hand box never comes on, while her copy got the same triggers 20 to 30 ms later and in 3
    /// of 4 rows left Roar Antic: its next HandSlam put her hand box on in the friend's game alone (NOTES 2129). A copy
    /// still in its transition out of Roar Antic is put back too: skipping one let the host's next slam take it there
    /// (animator_align, pair 4, align-fix-1). Not when the copy was given a trigger this frame (its Animator has not taken
    /// it yet), nor for a state it has not.
    /// </summary>
    private static void AlignAnimator(Animator animator, int hostState, float hostTime) {
        if (hostState == 0 || !animator.isActiveAndEnabled || !AlignsAnimators()) return;
        if (TriggeredFrame.TryGetValue(animator.GetInstanceID(), out var frame) && frame == UnityEngine.Time.frameCount) return;
        if (FromState(animator).fullPathHash == hostState || !animator.HasState(0, hostState)) return;
        animator.Play(hostState, 0, hostTime);
    }

    /// <summary>
    /// (coop, 0.7 hits) Whether a copy's Animator is aligned (AlignAnimator). Not inlined: animator_align's twin skips it,
    /// which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool AlignsAnimators() => true;

    #endregion

    #region ResetAnimatorTrigger

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ResetAnimatorTrigger action) {
        data.Packet.Write(action.trigger.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ResetAnimatorTrigger action) {
        var trigger = data.Packet.ReadString();
        var animator = GetAnimator(action.Fsm, action.gameObject);
        if (animator != null) {
            animator.ResetTrigger(trigger);
        }
    }

    #endregion

    /// <summary>Gets the Animator on the action's target object, or null if it has none.</summary>
    private static Animator? GetAnimator(HutongGames.PlayMaker.Fsm? fsm, HutongGames.PlayMaker.FsmOwnerDefault target) {
        var gameObject = fsm?.GetOwnerDefaultTarget(target);
        return gameObject == null ? null : gameObject.GetComponent<Animator>();
    }
}
