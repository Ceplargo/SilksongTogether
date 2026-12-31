using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Game.Client.Entity.Action;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.

namespace SSMP.Game.Client.Entity;

/// <summary>
/// Class that manages initializing client-side entities to ensure they have correct references within FSM actions
/// to game objects (such as child objects).
/// </summary>
internal static class EntityInitializer {
    /// <summary>
    /// Array of state names that indicates that it is a initializing state.
    /// </summary>
    private static readonly string[] InitStateNames = [
        // (coop, 0.7 Sounds A, known-differences row 64) a start state that fills the FSM's object variables with its
        // children (the Second Sentinel's Get Ref: FindNamedChild for its Audio Loop Voice, Parry Flash, WindSlash
        // Effect and 30 more, then Init); a copy made before it ran had them all empty, so its copied voice and effects
        // acted on nothing and played on the room host's screen alone
        "get ref",
        "init",
        "initiate",
        "initialise",
        "initialize",
        "dormant",
        "pause",
        "init pause",
        "deparents",
        "opened" // For battle gates
    ];

    /// <summary>
    /// Array of types that should be removed from client-side enemies so it doesn't interfere with remote behaviour.
    /// </summary>
    private static readonly Type[] ToRemoveTypes = [
        typeof(Walker),
        typeof(BigCentipede),
        typeof(Crawler),
        typeof(WallClinger)  // (coop, 0.7.3) a Woodtock's climb
    ];

    /// <summary>
    /// Array of types of actions that should be skipped during initialization. 
    /// </summary>
    private static readonly Type[] ToSkipTypes = [
        typeof(Tk2dPlayAnimation),
        typeof(HutongGames.PlayMaker.Actions.ActivateAllChildren),
        typeof(SetCollider) // TODO: test whether this has effects on other entities during host transfer (this was
        // added for battle gates)
    ];

    /// <summary>(coop, 0.7.1 looks) Whether a takeover runs an original's init states now (TakeoverStates.KeepsHeld).</summary>
    internal static bool ReplaysAtTakeover { get; private set; }

    /// <summary>(coop, 0.7.1 looks) <see cref="InitializeFsm"/> of an original at a takeover.</summary>
    public static void ReplayInit(PlayMakerFSM fsm) {
        ReplaysAtTakeover = true;
        try {
            InitializeFsm(fsm);
        } finally {
            ReplaysAtTakeover = false;
        }
    }

    /// <summary>
    /// Initialize the FSM of a client entity by finding initialize states and executing the actions in those states.
    /// </summary>
    /// <param name="fsm">The FSM to initialize.</param>
    public static void InitializeFsm(PlayMakerFSM fsm) {
        // Create a list of states to initialize later
        var statesToInit = new List<FsmState>();
        // Keep track of the indices where the individual initialization states begin in our final list
        var indices = new int[InitStateNames.Length];

        CheckPreProcessFsm(fsm);
        TakeMemoryEffects(fsm);
        TakeOwnCorpse(fsm);

        // Go over each state in the FSM
        foreach (var state in fsm.FsmStates) {
            var stateName = state.Name.ToLower();
            var index = Array.IndexOf(InitStateNames, stateName);
            // (coop, 0.4) a Swamp Mosquito's "Start at Node?" sets its Idle Point free (TakeoverStates.InitsLikeDeparents);
            // (0.5) a Song Automaton Fly Spike's Control's "Deparent" its Patrol and Start Point; (0.6) a Black Thread
            // Core's "Abyss Whip Match Scale Sign" its whip's x scale
            if (index == -1 && TakeoverStates.InitsLikeDeparents(stateName, fsm.FsmName,
                    TakeoverStates.BaseName(fsm.gameObject.name))) index = Array.IndexOf(InitStateNames, "deparents");
            // (coop, 0.7.3) a pirate its captain calls takes its corpse in Summon Init
            if (index == -1 && TakeoverStates.ReadiesCalled(stateName,
                    fsm.FsmVariables.FindFsmBool("Summon Battler")?.Value == true)) {
                index = Array.IndexOf(InitStateNames, "deparents");
            }

            // Check if it is a "init" state
            if (index == -1 || stateName == "get ref" && !InitsGetRef()) {
                continue;
            }

            // Then insert it at the correct index according to our tracked indices
            statesToInit.Insert(indices[index], state);
            // Increase all indices that come after, since we inserted something before
            for (var i = index; i < indices.Length; i++) {
                indices[i]++;
            }
        }

        // Now we can loop over the states in the same order as our "InitStateNames" array
        foreach (var state in statesToInit) {
            Logger.Debug($"Found initialization state: {state.Name}, executing actions");

            // Go over each action and try to execute it by applying empty data to it
            foreach (var action in state.Actions) {
                if (!action.Enabled) {
                    continue;
                }

                // (coop, 0.6 enemies A) the game runs none of a state's later actions once a SendEventByScale leaves
                // it (a core facing right skips its whip's match: TakeoverStates.SetsCoreWhipSign)
                if (action is SendEventByScale byScale && LeavesByScale(byScale)) {
                    break;
                }

                if (ToSkipTypes.Contains(action.GetType())) {
                    continue;
                }

                if (action is CreateObject made && EntitySpawnRules.OnlyRunnerMakes(made.gameObject.Value?.name)) {
                    continue;
                }

                if (!EntityFsmActions.SupportedActionTypes.Contains(action.GetType())) {
                    continue;
                }

                if (action.Fsm == null) {
                    Logger.Error($"FSM in action for state '{state.Name}', action '{action.GetType()}' is null");
                    continue;
                }

                Logger.Debug($"  Executing action {action.GetType()} for initialization");

                EntityFsmActions.ApplyNetworkDataFromAction(null, action);
            }
        }
    }

    /// <summary>
    /// (coop, 0.7.1 looks) Gives the FSM's enemy the hit sparks and death burst its Set Memory Version state gives it,
    /// where that state's own test of the map zone holds (MemoryEffects). Set here, not run: the two actions are not
    /// among the supported ones, which would send them.
    /// </summary>
    private static void TakeMemoryEffects(PlayMakerFSM fsm) {
        foreach (var state in fsm.FsmStates) {
            var actions = MemoryEffects.Reached(state.Name, state.Actions, action => action.Enabled &&
                action is CheckCurrentMapZoneEnum zone &&
                MemoryEffects.Leaves(zone.IsTrue, zone.trueEvent?.Name, zone.falseEvent?.Name));
            foreach (var action in actions.Where(action => action.Enabled)) {
                if (action is SetEnemyHitEffectsProfile { Profile.Value: EnemyHitEffectsProfile sparks } hit &&
                    hit.Fsm.GetOwnerDefaultTarget(hit.Target) is { } struck &&
                    struck.TryGetComponent<EnemyHitEffectsRegular>(out var hitEffects)) {
                    hitEffects.Profile = sparks;
                } else if (action is SetEnemyDeathEffectsProfile { Profile.Value: EnemyDeathEffectsProfile burst } death &&
                           death.Fsm.GetOwnerDefaultTarget(death.Target) is { } dying &&
                           dying.TryGetComponent<EnemyDeathEffectsRegular>(out var deathEffects)) {
                    deathEffects.Profile = burst;
                }
            }
        }
    }

    /// <summary>
    /// (coop, 0.7.3) Gives the FSM's enemy the corpse its Normal state gives it (OwnCorpse). Set here, not run: the action
    /// is not among the supported ones, which would send it.
    /// </summary>
    private static void TakeOwnCorpse(PlayMakerFSM fsm) {
        foreach (var state in fsm.FsmStates) {
            foreach (var action in state.Actions) {
                if (action is SetPropertyV2 { Enabled: true, TargetProperty: { } property } &&
                    OwnCorpse.Takes(state.Name, property.PropertyName)) {
                    property.SetValue();
                }
            }
        }
    }

    /// <summary>(coop, 0.7) Whether a copy runs its FSM's Get Ref state. Not inlined: its twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool InitsGetRef() => true;

    /// <summary>
    /// (coop, 0.6 enemies A) Whether this SendEventByScale leaves its state on the copy, as it would in the game: the
    /// scale it reads (world or local, x or y) and the event it sends for that scale's sign (TakeoverStates).
    /// </summary>
    private static bool LeavesByScale(SendEventByScale action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null) {
            return false;
        }

        var scale = action.space == Space.World ? target.transform.lossyScale : target.transform.localScale;
        return TakeoverStates.ScaleEventLeaves(action.xScale ? scale.x : scale.y, action.positiveEvent?.Name,
            action.negativeEvent?.Name);
    }

    /// <summary>
    /// Remove all types that should be removed from a client-side entity object.
    /// </summary>
    /// <param name="gameObject">The game object on which to remove the types.</param>
    /// <param name="entityType">The registered entity type.</param>
    public static void RemoveClientTypes(GameObject gameObject, EntityType entityType) {
        // Keep Rigidbody2D components alive. Native death and corpse components cache their bodies during Awake;
        // destroying one here leaves callbacks such as ActiveCorpse.Update and SetParticleScale.OnUpdate with a
        // Unity-null reference. Remote controller bodies are still made kinematic so they cannot simulate locally.
        if (entityType != EntityType.GrassBall) {
            foreach (var rigidbody in gameObject.GetComponentsInChildren<Rigidbody2D>(true)) {
                if (rigidbody != null) {
                    ConfigureClientRigidbody(rigidbody);
                }
            }

            ConfigureClientParticles(gameObject);
        }

        if (FlockCopies.TracksFlockCopies()) {
            // Keep the receiver alive for its trigger/singing listeners, but let only the scene host fly or hide it.
            foreach (var flock in gameObject.GetComponentsInChildren<FlockFlyer>(true)) flock.enabled = false;
        }

        foreach (var type in ToRemoveTypes) {
            foreach (var component in gameObject.GetComponentsInChildren(type, true)) {
                if (component == null) {
                    continue;
                }

                if (component is Behaviour behaviour) {
                    behaviour.enabled = false;
                }

                // (coop, 0.7.3) an idle Crawler listens for the first hit (Crawler.Awake, ambientIdle) and never stops:
                // gone, it threw inside every hit on the copy, and the rest of that hit was lost (the bounce of a down
                // slash, a slash's recoil, the stun, a pin's stop; Tut_02, NOTES 3576)
                if (component is Crawler crawler && crawler.TryGetComponent<HealthManager>(out var health)) {
                    health.TookDamage -= crawler.EndAmbientIdle;
                }

                UnityEngine.Object.Destroy(component);
            }
        }
    }

    /// <summary>
    /// A copy is moved by setting where it is, so its particle systems measure its movement from the transform: from
    /// its body they took a copied velocity the copy no longer had (the host's every-frame slowing down is not copied),
    /// and an emitter per distance moved, Trobbio's glitter, poured out sparkles while he hovered on the friend's screen.
    /// </summary>
    /// <param name="gameObject">The client-side entity object.</param>
    internal static void ConfigureClientParticles(GameObject gameObject) {
        foreach (var particleSystem in gameObject.GetComponentsInChildren<ParticleSystem>(true)) {
            var main = particleSystem.main;
            if (main.emitterVelocityMode == ParticleSystemEmitterVelocityMode.Rigidbody) {
                main.emitterVelocityMode = ParticleSystemEmitterVelocityMode.Transform;
            }
        }
    }

    /// <summary>
    /// The body type each client-side rigidbody had before <see cref="ConfigureClientRigidbody"/> made it kinematic,
    /// boxed, so a corpse that comes out of a copy can get its own back.
    /// </summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Rigidbody2D, object> OriginalBodyTypes =
        new();

    /// <summary>
    /// Makes one client-side rigidbody non-authoritative unless it is owned by corpse logic.
    /// </summary>
    /// <param name="rigidbody">The client rigidbody to configure.</param>
    internal static void ConfigureClientRigidbody(Rigidbody2D rigidbody) {
        if (IsCorpseRigidbody(rigidbody) || PickupsFall() && IsPickup(rigidbody)) {
            return;
        }

        if (!OriginalBodyTypes.TryGetValue(rigidbody, out _)) {
            OriginalBodyTypes.Add(rigidbody, rigidbody.bodyType);
        }

        rigidbody.bodyType = RigidbodyType2D.Kinematic;
    }

    /// <summary>
    /// The body type a client-side rigidbody had before SSMP made it kinematic, or null when SSMP never changed it.
    /// </summary>
    /// <param name="rigidbody">The client rigidbody.</param>
    internal static RigidbodyType2D? OriginalBodyType(Rigidbody2D rigidbody) =>
        OriginalBodyTypes.TryGetValue(rigidbody, out var type) ? (RigidbodyType2D) type : null;

    /// <summary>
    /// (coop, 0.7.2) Whether an item an enemy carries keeps its own body on the copy. Off only in berry_once+fall and
    /// holder_items' twin.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PickupsFall() => true;

    /// <summary>
    /// Whether this is an item its enemy lets fall as it dies: an Aspid Collector's Mossberry, which its own FSM collects,
    /// or (0.7.4) a CollectableItemPickup (Dust_06's Simple Key, Coral_39's Grey Memento, Coral_29's).
    /// It lies hidden under the enemy until then; kinematic, it kept its throw's speed and rose through the ceiling.
    /// </summary>
    private static bool IsPickup(Rigidbody2D rigidbody) =>
        rigidbody.GetComponent<CollectableItemPickup>() != null ||
        rigidbody.GetComponents<PlayMakerFSM>().Any(f => f.FsmName == "Control" && f.Fsm.GetState("Collect") != null);

    /// <summary>
    /// Checks whether a rigidbody belongs to a corpse hierarchy whose native lifecycle requires the original body.
    /// </summary>
    /// <param name="rigidbody">The rigidbody to classify.</param>
    /// <returns>Whether the rigidbody is owned by corpse logic.</returns>
    private static bool IsCorpseRigidbody(Rigidbody2D rigidbody) {
        if (rigidbody.GetComponent<Corpse>() != null ||
            rigidbody.GetComponent<CorpseItems>() != null ||
            rigidbody.GetComponentInParent<Corpse>() != null ||
            rigidbody.GetComponentInParent<CorpseItems>() != null) {
            return true;
        }

        // ActiveCorpse caches GetComponent<Rigidbody2D>() on the same object.
        return rigidbody.GetComponent<ActiveCorpse>() != null;
    }

    /// <summary>
    /// Check whether the given FSM needs to be pre-processed by doing a loop over all states and actions to see if
    /// any references to the FSM are missing, which causes issues if we want to hook or initialize the FSM.
    /// </summary>
    /// <param name="fsm">The PlayMaker FSM to check and potentially pre-process.</param>
    public static void CheckPreProcessFsm(PlayMakerFSM fsm) {
        foreach (var state in fsm.FsmStates) {
            if (state.Fsm == null) {
                Logger.Debug($"Reference to FSM in state '{state.Name}' was null, pre-processing FSM...");
                fsm.Preprocess();
                break;
            }

            var wasPreProcessed = false;
            foreach (var action in state.Actions) {
                if (action.Fsm == null) {
                    Logger.Debug(
                        $"Reference to FSM in action '{action.GetType()}' in state '{state.Name}' was null, pre-processing FSM..."
                    );
                    fsm.Preprocess();
                    wasPreProcessed = true;
                    break;
                }
            }

            if (wasPreProcessed) {
                break;
            }
        }
    }
}
