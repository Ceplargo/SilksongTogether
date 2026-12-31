using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using SSMP.Animation.Effects.Movement;
using SSMP.Animation.Effects.Tools;
using SSMP.Hooks;
using SSMP.Internals;
using SSMP.Networking.Client;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using SSMP.Game.Client.Save;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client;

/// <summary>
/// Registers and owns standalone multiplayer patches for player-only interactions, enemy target actions,
/// camera locks, damage feedback, and transition filtering.
/// </summary>
internal partial class GamePatcher {
    /// <summary>
    /// Binding flags used to access private instance members through reflection.
    /// </summary>
    private const BindingFlags InstanceNonPublicFlags = BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>
    /// Binding flags used to access public instance members through reflection.
    /// </summary>
    private const BindingFlags InstancePublicFlags = BindingFlags.Public | BindingFlags.Instance;

    /// <summary>
    /// Binding flags used to access private, public, and static members through reflection.
    /// </summary>
    private const BindingFlags StaticNonPublicPublicFlags =
        BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    /// <summary>
    /// Hook for retargeting <see cref="ChaseObject"/> movement before the original buzz chase logic runs.
    /// </summary>
    private Hook? _chaseObjectDoBuzzHook;

    /// <summary>
    /// Hook for retargeting <see cref="ChaseObjectV2"/> movement before the original chase logic runs.
    /// </summary>
    private Hook? _chaseObjectV2DoChaseHook;

    /// <summary>
    /// IL hook for suppressing local-only tink feedback and correcting remote-hit tink effects.
    /// </summary>
    private ILHook? _tinkEffectOnTriggerEnter2DHook;

    /// <summary>
    /// IL hook for suppressing local-only invincibility feedback caused by remote player hits.
    /// </summary>
    private ILHook? _healthManagerInvincibleHook;

    /// <summary>(coop) The IL hook on HardLandEffect.OnEnable's camera shake, for a copy's hard landing.</summary>
    private ILHook? _hardLandShakeHook;

    /// <summary>
    /// IL hook for preventing remote player hits from granting local-only rewards or side effects.
    /// </summary>
    private ILHook? _healthManagerTakeDamageHook;
    private Hook? _healthManagerTakeDamageDetour;

    /// <summary>
    /// (coop) Hooks for a copied swing's stun: HealthManager.Hit notes its hit's source and whether it is a first hit
    /// while it runs, and ApplyStunDamage lets a copied swing stun each enemy once (<see cref="RemoteStuns"/>).
    /// </summary>
    private Hook? _healthManagerHitHook;

    /// <summary>(coop, 0.7.1 hits) Marks this game's own damage tick's drop as a tick (HealthManagerComponent.NoteOwnTick).</summary>
    private Hook? _healthManagerTagDamageHook;

    /// <summary>
    /// (coop, 0.3.21 Task 8) A remote attack's hits counted as the other player's while they are applied, and the
    /// camera shakes they set off kept to the rule (<see cref="ShakeView"/>, <see cref="RemoteShakes"/>).
    /// </summary>
    private Hook? _damageEnemiesProcessDamageBufferHook;

    /// <summary>(coop, 0.7 hits) A breaker's break or hit on a Breakable (PropHits): a copy's passes props by, the
    /// scene host's original's is sent.</summary>
    private Hook? _breakableBreakFromBreakerHook;

    private Hook? _breakableHitFromBreakerHook;

    /// <summary>(coop, 0.7 sounds B) A body's touch on a chain link (ChainTouches): a copy's passes by, the scene host's
    /// original's is sent.</summary>
    private Hook? _chainLinkCollisionHook;
    private Hook? _damageHeroCollisionHook, _damageHeroThunkHook;

    /// <summary>(0.7 sounds A) A taken-over original's clip replayed from frame 0 (TakenClips).</summary>
    private Hook? _playWithEventsHook;

    private Hook? _cameraShakeManagerDoShakeHook;
    private Hook? _freezeOnEnableHook;

    /// <summary>(coop) The hook on AudioEventManager.TryPlayAudioClip, for KillSounds.</summary>
    private Hook? _audioEventPlayHook;

    private Hook? _healthManagerApplyStunDamageHook;

    private static GameObject? _hitSource;
    private static bool _hitIsFirst;

    /// <summary>
    /// Hook for filtering local-only PlayMaker method calls such as hero recoil and bounce feedback.
    /// </summary>
    private Hook? _callMethodProperDoMethodCallHook;

    /// <summary>
    /// Hook for allowing camera lock checks to remain valid while connected and paused.
    /// </summary>
    private Hook? _cameraLockAreaIsInApplicableGameStateHook;

    /// <summary>
    /// Hook for guarding <see cref="Crawler.StopCrawling"/> against destruction-time null reference errors.
    /// </summary>
    private Hook? _crawlerStopCrawlingHook;

    /// <summary>
    /// Hook that repairs SetParticleScale's cached parent state when a death effect is reparented or detached.
    /// </summary>
    private Hook? _setParticleScaleParentChangedHook;

    /// <summary>
    /// Hook for guarding <see cref="WalkerV2.StopWalking"/> against destruction-time null reference errors.
    /// </summary>
    private Hook? _walkerV2StopWalkingHook;

    /// <summary>
    /// Hook for guarding <see cref="Walker.Stop"/> against destruction-time null reference errors.
    /// </summary>
    private Hook? _walkerStopHook;

    /// <summary>
    /// The NetClient instance to check if we are connected to a server.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// The static EntityManager instance used by enemy targeting to avoid scene-wide object scans.
    /// </summary>
    private static EntityManager? _entityManagerInstance;

    /// <summary>
    /// The hooks that are registered while connected to a server.
    /// </summary>
    private readonly List<Hook> _hooks = [];

    /// <summary>
    /// Whether knockback of the local player is currently suppressed because a remote player's attack is being
    /// processed. See <see cref="DamageEnemiesOnLateFixedUpdate"/>.
    /// </summary>
    private static bool _suppressHeroKnockback;

    /// <summary>
    /// (coop, 0.3.21) <paramref name="hit"/> run with the local player's knockback suppressed, as
    /// <see cref="DamageEnemiesOnLateFixedUpdate"/> does for a remote player's damager: a remote down slash's direct
    /// hit (<see cref="SSMP.Fsm.RemoteHeroDownAttack"/>) comes from its trigger, outside that hook.
    /// </summary>
    internal static bool AsRemoteAttack(Func<bool> hit) {
        var lastSuppress = _suppressHeroKnockback;
        _suppressHeroKnockback = KeepsLocalHeroOut();
        try {
            return hit();
        } finally {
            _suppressHeroKnockback = lastSuppress;
        }
    }

    /// <summary>
    /// (coop, 0.3.21) Whether a remote player's attack leaves the local hero and camera alone: every remote damager's
    /// knockback guard (<see cref="DamageEnemiesOnLateFixedUpdate"/>, <see cref="AsRemoteAttack"/>) and the tink's shake
    /// and recoil; a check's twin switches it off with a patch (pogo_hits, remote_tinks).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool KeepsLocalHeroOut() => true;

    public GamePatcher(NetClient netClient, EntityManager entityManager) {
        _netClient = netClient;
        _entityManagerInstance = entityManager;
    }

    /// <summary>
    /// Registers all gameplay hooks owned by this patcher.
    /// </summary>
    public void RegisterHooks() {
        _tinkEffectOnTriggerEnter2DHook = TryCreateILHook(
            typeof(TinkEffect),
            "TryDoTinkReactionNoDamager",
            TinkEffectOnTriggerEnter2D,
            parameterTypes: [
                typeof(GameObject), typeof(bool), typeof(bool), typeof(bool), typeof(Vector2).MakeByRefType()
            ]
        );

        _hardLandShakeHook = TryCreateILHook(typeof(HardLandEffect), "OnEnable", HardLandEffectOnEnable);

        _healthManagerInvincibleHook = TryCreateILHook(
            typeof(HealthManager), "Invincible", HealthManagerOnInvincible
        );

        _healthManagerTakeDamageHook = TryCreateILHook(
            typeof(HealthManager), "TakeDamage", HealthManagerOnTakeDamage
        );

        _healthManagerTakeDamageDetour = TryCreateHook(typeof(HealthManager), "TakeDamage", HealthManagerOnTakeDamageOnlyLanded);

        _healthManagerHitHook = TryCreateHook(typeof(HealthManager), "Hit", HealthManagerOnHit);
        _healthManagerTagDamageHook = TryCreateHook(typeof(HealthManager), "ApplyTagDamage", HealthManagerOnApplyTagDamage);

        _damageEnemiesProcessDamageBufferHook = TryCreateHook(
            typeof(DamageEnemies), "ProcessDamageBuffer", DamageEnemiesOnProcessDamageBuffer
        );
        _breakableBreakFromBreakerHook = TryCreateHook(
            typeof(Breakable), nameof(Breakable.BreakFromBreaker), BreakableOnBreakFromBreaker
        );
        _breakableHitFromBreakerHook = TryCreateHook(
            typeof(Breakable), nameof(Breakable.HitFromBreaker), BreakableOnHitFromBreaker
        );
        _chainLinkCollisionHook = TryCreateHook(
            typeof(ChainLinkInteraction), "OnCollisionEnter2D", ChainLinkOnCollisionEnter2D
        );
        _damageHeroCollisionHook = TryCreateHook(
            typeof(DamageHero), "OnCollisionEnter2D", DamageHeroOnCollisionEnter2D
        );
        _damageHeroThunkHook = TryCreateHook(
            typeof(DamageHero), "TerrainThunkCondition", DamageHeroOnTerrainThunkCondition
        );
        _playWithEventsHook = TryCreateHook(
            typeof(Tk2dPlayAnimationWithEvents), "DoPlayAnimationWithEvents", PlayWithEventsOnDoPlay
        );
        _cameraShakeManagerDoShakeHook = TryCreateHook(
            typeof(CameraShakeManager), "DoShake", CameraShakeManagerOnDoShake,
            parameterTypes: [typeof(ICameraShake), typeof(UnityEngine.Object), typeof(bool), typeof(bool), typeof(bool)]
        );

        _freezeOnEnableHook = TryCreateHook(typeof(FreezeMomentOnEnable), "DoFreeze", FreezeMomentOnEnableOnDoFreeze);

        _audioEventPlayHook = TryCreateHook(
            typeof(AudioEventManager), nameof(AudioEventManager.TryPlayAudioClip), AudioEventManagerOnTryPlayAudioClip,
            StaticNonPublicPublicFlags
        );

        _healthManagerApplyStunDamageHook = TryCreateHook(
            typeof(HealthManager), "ApplyStunDamage", HealthManagerOnApplyStunDamage
        );

        _callMethodProperDoMethodCallHook = TryCreateHook(
            typeof(CallMethodProper), "DoMethodCall", CallMethodProperOnDoMethodCall
        );

        _cameraLockAreaIsInApplicableGameStateHook = TryCreateHook(
            typeof(CameraLockArea),
            "IsInApplicableGameState",
            CameraLockAreaOnIsInApplicableGameState,
            StaticNonPublicPublicFlags
        );

        EventHooks.InteractableBaseAddInsideIL += ILInteractableBaseAddInside;
        EventHooks.InteractableBaseLocalAddInsideIL += ILInteractableBaseAddInside;

        EventHooks.TransitionPointOnTriggerEnter2DIL += ILTransitionPointOnTrigger2D;
        EventHooks.TransitionPointOnTriggerStay2DIL += ILTransitionPointOnTrigger2D;

        EventHooks.CameraLockAreaAwake += OnCameraLockAreaAwake;

        _chaseObjectDoBuzzHook = TryCreateHook(
            typeof(ChaseObject), "DoBuzz", OnChaseObjectDoBuzz, InstanceNonPublicFlags
        );

        _chaseObjectV2DoChaseHook = TryCreateHook(
            typeof(ChaseObjectV2), "DoChase", OnChaseObjectV2DoChase, InstanceNonPublicFlags
        );

        RegisterDetectionHooks();

        _crawlerStopCrawlingHook = TryCreateHook(
            typeof(Crawler),
            "StopCrawling",
            OnCrawlerStopCrawling
        );

        _setParticleScaleParentChangedHook = TryCreateHook(
            typeof(EnemyDeathEffects).Assembly.GetType("SetParticleScale"),
            "OnTransformParentChanged",
            OnSetParticleScaleParentChanged
        );

        _walkerV2StopWalkingHook = TryCreateHook(
            typeof(WalkerV2),
            "StopWalking",
            OnWalkerV2StopWalking
        );

        _walkerStopHook = TryCreateHook(
            typeof(Walker),
            "Stop",
            OnWalkerStop,
            parameterTypes: typeof(Walker.StopReasons)
        );

        RegisterAggressionHooks();
        RegisterThrownToolHooks();

        AddHook(typeof(AudioSource), nameof(AudioSource.Play), AudioSourceOnPlay, Type.EmptyTypes);
        AddHook(typeof(FlingObject), nameof(FlingObject.OnEnter), FlingObjectOnEnter);
        AddHook(typeof(HealthManager), "SpawnItemDrop", HealthManagerSpawnItemDrop);
        AddHook(typeof(HealthManager), nameof(HealthManager.ApplyExtraDamage), HealthManagerOnApplyExtraDamage, [typeof(HitInstance)]);
        AddHook(typeof(RespawnEnemyInScene), "Respawn", RespawnEnemyInSceneOnRespawn);
        if (typeof(FlingUtils).GetMethod(nameof(FlingUtils.FlingObject), BindingFlags.Public | BindingFlags.Static, null,
                [typeof(FlingUtils.SelfConfig), typeof(Transform), typeof(Vector3)], null) is { } fling) {
            _hooks.Add(new Hook(fling, FlingUtilsFlingObject));
        } else {
            Logger.Error("Could not hook FlingUtils#FlingObject: method does not exist");
        }
        // (coop, 0.7.1 hits) the Cogwork Dancers' loose metal, thrown alike in every game (HitPieces)
        AddHook(typeof(EnemyHitEffectsProfile), nameof(EnemyHitEffectsProfile.SpawnEffects), HitEffectsOnSpawn);
        AddHook(typeof(EnemyHitEffectsProfile), "Get", HitEffectsOnGet, Type.EmptyTypes);
        AddHook(typeof(EnemyHitEffectsProfile.ProfileSection), "PlayRandomVibration", HitEffectsOnVibration);
        if (typeof(FlingUtils).GetMethod(nameof(FlingUtils.SpawnAndFling), BindingFlags.Public | BindingFlags.Static, null,
                [typeof(FlingUtils.Config), typeof(Transform), typeof(Vector3), typeof(List<GameObject>), typeof(float)],
                null) is { } spawnAndFling) {
            _hooks.Add(new Hook(spawnAndFling, FlingUtilsOnSpawnAndFling));
        } else {
            Logger.Error("Could not hook FlingUtils#SpawnAndFling: method does not exist");
        }
        AddHook(typeof(FlingChildrenOnStart), "DoFling", FlingChildrenOnFling);
        if (typeof(EventRegister).GetMethod(nameof(EventRegister.SendEvent), BindingFlags.Public | BindingFlags.Static, null,
                [typeof(string), typeof(GameObject)], null) is { } sendEvent) {
            _hooks.Add(new Hook(sendEvent, EventRegisterOnSend));
        } else {
            Logger.Error("Could not hook EventRegister#SendEvent: method does not exist");
        }
        AddHook(typeof(EventRegister), nameof(EventRegister.ReceiveEvent), EventRegisterOnReceive); // (coop, 0.7.3)
        AddHook(typeof(ObjectBounce), "OnCollisionEnter2D", ObjectBounceOnCollision);
        AddHook(typeof(DamageEnemies), nameof(DamageEnemies.LateFixedUpdate), DamageEnemiesOnLateFixedUpdate);
        // (coop, 0.7 looks, fix 4(b)) a room FSM's collision break by the scene host's original goes to the other games
        AddHook(typeof(HutongGames.PlayMaker.Actions.Collision2dEvent), "CollisionEnter2D", Collision2dEventOnEnter,
            [typeof(Collision2D)]);
        AddHook(typeof(HutongGames.PlayMaker.Actions.Collision2dEventLayer), "DoCollisionEnter2D",
            Collision2dEventLayerOnEnter, [typeof(Collision2D)]);
        AddHook(typeof(HeroController), nameof(HeroController.CanRecoil), HeroControllerOnCanRecoil);
        AddHook(typeof(HeroController), nameof(HeroController.RecoilDown), HeroControllerOnRecoilDown);
        // (coop, 0.3.21) the soft landings the game spawns for this game's hero: Landing sends only those
        AddHook(typeof(HeroController), nameof(HeroController.SpawnSoftLandingPrefab), HeroControllerOnSoftLanding);
        AddHook(typeof(HeroController), nameof(HeroController.PlaySoftLandingEffect), HeroControllerOnSoftLanding);
        // (coop, 0.3.21) this game's hero's landings on a tilting platform: RemoteTouches sends them
        AddHook(typeof(TiltPlat), "OnCollisionEnter2D", TiltPlatOnCollisionEnter2D);
        // (coop, 0.3.21) this game's hero's dirt falls from a dusty platform: RemoteTouches sends them
        AddHook(typeof(DustyPlatform), "OnCollisionEnter2D", DustyPlatformOnCollisionEnter2D);
        // (coop, 0.3.21) an enemy copy presses the bone segments its original's game sends (CopyPresses)
        AddHook(typeof(BoneSegment), "OnTriggerEnter2D", BoneSegmentOnTrigger);
        AddHook(typeof(BoneSegment), "OnTriggerExit2D", BoneSegmentOnTrigger);
        AddHook(typeof(BouncePod), nameof(BouncePod.Hit), IgnoreRemoteHit<BouncePod>);
        AddHook(typeof(BounceBalloon), nameof(BounceBalloon.Hit), IgnoreRemoteHit<BounceBalloon>);
        // (coop, 0.7.3) the boatman's fishing: each game has its own fish, so another player's copied swing is no hit here
        AddHook(typeof(CatchingGameFish), nameof(CatchingGameFish.Hit), IgnoreRemoteHit<CatchingGameFish>);
        AddHook(typeof(BreakableHolder), nameof(BreakableHolder.Hit), StruckThingOnHit<BreakableHolder>);
        AddHook(typeof(RosaryCache), nameof(RosaryCache.Hit), StruckThingOnHit<RosaryCache>);
        AddHook(typeof(HutongGames.PlayMaker.Actions.ReceivedDamageBase),
            nameof(HutongGames.PlayMaker.Actions.ReceivedDamageBase.Hit), ReceivedDamageOnHit);
        AddHook(typeof(HitResponse), nameof(HitResponse.Hit), HitResponseOnHit);
        AddHook(typeof(HutongGames.PlayMaker.Actions.CheckTrackTriggerCountV2), // (coop, 0.7.3)
            nameof(HutongGames.PlayMaker.Actions.CheckTrackTriggerCountV2.CheckCount), TrackTriggerCountOnCheck);
        AddHook(typeof(HitRigidbody2D), nameof(HitRigidbody2D.Hit), HitRigidbody2DOnHit);
        AddHook(typeof(HeroController), nameof(HeroController.SilkGain), HeroControllerOnSilkGain, Type.EmptyTypes);
        AddHook(
            typeof(NailSlashTerrainThunk),
            nameof(NailSlashTerrainThunk.OnCollisionEnter2D),
            NailSlashTerrainThunkOnCollisionEnter2D
        );
    }

    /// <summary>
    /// Creates a runtime detour for an instance or static method when that method exists in the current game version.
    /// </summary>
    /// <param name="type">The type that declares the target method.</param>
    /// <param name="methodName">The name of the target method.</param>
    /// <param name="detour">The delegate that replaces the target method.</param>
    /// <param name="flags">Binding flags used to resolve the target method.</param>
    /// <param name="parameterTypes">The target method's parameter types when overload resolution is required.</param>
    /// <returns>The registered hook, or <see langword="null"/> when registration fails.</returns>
    private static Hook? TryCreateHook(
        Type? type,
        string methodName,
        Delegate detour,
        BindingFlags flags = InstancePublicFlags | InstanceNonPublicFlags,
        params Type[] parameterTypes
    ) {
        if (type == null) {
            Logger.Error($"Could not find type for #{methodName}; hook was not registered");
            return null;
        }

        var method = parameterTypes.Length == 0
            ? type.GetMethod(methodName, flags)
            : type.GetMethod(methodName, flags, null, parameterTypes, null);

        if (method == null) {
            Logger.Error($"Could not find {type.FullName}#{methodName}; hook was not registered");
            return null;
        }

        try {
            return new Hook(method, detour);
        } catch (Exception e) {
            Logger.Error($"Could not hook {type.FullName}#{methodName}:\n{e}");
            return null;
        }
    }

    /// <summary>
    /// Creates a runtime IL detour for an instance or static method when that method exists in the current game version.
    /// </summary>
    /// <param name="type">The type that declares the target method.</param>
    /// <param name="methodName">The name of the target method.</param>
    /// <param name="manipulator">The IL manipulator that patches the target method body.</param>
    /// <param name="flags">Binding flags used to resolve the target method.</param>
    /// <param name="parameterTypes">The target method's parameter types when overload resolution is required.</param>
    /// <returns>The registered IL hook, or <see langword="null"/> when registration fails.</returns>
    private static ILHook? TryCreateILHook(
        Type type,
        string methodName,
        ILContext.Manipulator manipulator,
        BindingFlags flags = InstancePublicFlags | InstanceNonPublicFlags,
        params Type[] parameterTypes
    ) {
        var method = parameterTypes.Length == 0
            ? type.GetMethod(methodName, flags)
            : type.GetMethod(methodName, flags, null, parameterTypes, null);

        if (method == null) {
            Logger.Error($"Could not find {type.FullName}#{methodName}; hook was not registered");
            return null;
        }

        try {
            return new ILHook(method, manipulator);
        } catch (Exception e) {
            Logger.Error($"Could not hook {type.FullName}#{methodName}:\n{e}");
            return null;
        }
    }

    /// <summary>
    /// Deregisters and disposes all gameplay hooks owned by this patcher.
    /// </summary>
    public void DeregisterHooks() {
        _tinkEffectOnTriggerEnter2DHook?.Dispose();
        _tinkEffectOnTriggerEnter2DHook = null;

        _healthManagerInvincibleHook?.Dispose();
        _hardLandShakeHook?.Dispose();
        _hardLandShakeHook = null;
        _healthManagerInvincibleHook = null;

        _healthManagerTakeDamageHook?.Dispose();
        _healthManagerTakeDamageHook = null;

        _healthManagerTakeDamageDetour?.Dispose();
        _healthManagerTakeDamageDetour = null;

        _healthManagerHitHook?.Dispose();
        _healthManagerHitHook = null;
        _healthManagerTagDamageHook?.Dispose();
        _healthManagerTagDamageHook = null;
        _damageEnemiesProcessDamageBufferHook?.Dispose();
        _damageEnemiesProcessDamageBufferHook = null;
        _breakableBreakFromBreakerHook?.Dispose();
        _breakableBreakFromBreakerHook = null;
        _breakableHitFromBreakerHook?.Dispose();
        _breakableHitFromBreakerHook = null;
        _chainLinkCollisionHook?.Dispose();
        _chainLinkCollisionHook = null;
        _damageHeroCollisionHook?.Dispose();
        _damageHeroCollisionHook = null;
        _damageHeroThunkHook?.Dispose();
        _damageHeroThunkHook = null;
        _playWithEventsHook?.Dispose();
        _playWithEventsHook = null;
        _cameraShakeManagerDoShakeHook?.Dispose();
        _cameraShakeManagerDoShakeHook = null;
        _freezeOnEnableHook?.Dispose();
        _freezeOnEnableHook = null;
        _audioEventPlayHook?.Dispose();
        _audioEventPlayHook = null;

        _healthManagerApplyStunDamageHook?.Dispose();
        _healthManagerApplyStunDamageHook = null;

        _callMethodProperDoMethodCallHook?.Dispose();
        _callMethodProperDoMethodCallHook = null;

        _cameraLockAreaIsInApplicableGameStateHook?.Dispose();
        _cameraLockAreaIsInApplicableGameStateHook = null;

        EventHooks.InteractableBaseAddInsideIL -= ILInteractableBaseAddInside;
        EventHooks.InteractableBaseLocalAddInsideIL -= ILInteractableBaseAddInside;

        EventHooks.TransitionPointOnTriggerEnter2DIL -= ILTransitionPointOnTrigger2D;
        EventHooks.TransitionPointOnTriggerStay2DIL -= ILTransitionPointOnTrigger2D;

        EventHooks.CameraLockAreaAwake -= OnCameraLockAreaAwake;

        _chaseObjectDoBuzzHook?.Dispose();
        _chaseObjectDoBuzzHook = null;

        _chaseObjectV2DoChaseHook?.Dispose();
        _chaseObjectV2DoChaseHook = null;

        DisposeDetectionHooks();
        DisposeAggressionHooks();

        _crawlerStopCrawlingHook?.Dispose();
        _crawlerStopCrawlingHook = null;

        _setParticleScaleParentChangedHook?.Dispose();
        _setParticleScaleParentChangedHook = null;

        _walkerV2StopWalkingHook?.Dispose();
        _walkerV2StopWalkingHook = null;

        _walkerStopHook?.Dispose();
        _walkerStopHook = null;

        foreach (var hook in _hooks) {
            hook.Dispose();
        }

        _hooks.Clear();
        _suppressHeroKnockback = false;
    }

    /// <summary>
    /// Create a hook for the method with the given name on the given type and store it, so it can be disposed when
    /// de-registering the hooks.
    /// </summary>
    /// <param name="type">The type that declares the method to hook.</param>
    /// <param name="methodName">The name of the method to hook.</param>
    /// <param name="detour">The delegate that replaces the method.</param>
    private void AddHook(Type type, string methodName, Delegate detour, Type[]? parameterTypes = null) {
        var flags = InstanceNonPublicFlags | InstancePublicFlags;
        var method = parameterTypes == null ? type.GetMethod(methodName, flags)
            : type.GetMethod(methodName, flags, null, parameterTypes, null);
        if (method == null) {
            Logger.Error($"Could not hook {type.Name}#{methodName}: method does not exist");
            return;
        }

        _hooks.Add(new Hook(method, detour));
    }

    /// <summary>(coop, 0.7.1 hits) The throw going on now (HitPieces): its number, and where the next kind of piece counts from.</summary>
    private static (int Seed, int Made)? _throw;

    /// <summary>Runs a throw with its own random numbers, then goes on with the game's.</summary>
    private static void Throw(int seed, Action run) {
        var state = UnityEngine.Random.state;
        UnityEngine.Random.InitState(seed);
        _throw = (seed, 0);
        try {
            run();
        } finally {
            _throw = null;
            UnityEngine.Random.state = state;
        }
    }

    private bool ThrowsHere => _netClient.IsConnected && global::GameManager.instance &&
                               HitPieces.InRoom(global::GameManager.instance.sceneName);

    private bool ThrowsAlike(Component thrower) =>
        ThrowsHere && thrower && HitPieces.Throws(global::GameManager.instance.sceneName, thrower.name) && HitPieces.Alike();

    /// <summary>(coop, 0.7.2) The crest another player's copy wears, by its object (set by PlayerManager).</summary>
    internal static Func<GameObject, CrestType?>? CrestOf;

    /// <summary>The hero config of the other player whose hit's effects are being made now, null for this game's hero.</summary>
    private static HeroControllerConfig? _hitterConfig;

    /// <summary>
    /// (coop, 0.7.2, NOTES 3238) An enemy's hit sound and effects have a kind of their own for a cloakless hero, which
    /// the game picks by the hero of the game it runs in (EnemyHitEffectsProfile.Get): the hitter's crest picks here.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // hit_by_whom's twin skips it: null, this game's own hero
    private static HeroControllerConfig? ByWhom(GameObject? source) =>
        RemotePlayerOf(source) is { } player && CrestOf?.Invoke(player) is { } crest
            ? ToolItemManager.GetCrestByName(crest.ToInternal())?.HeroConfig is { } config && config
                ? config
                : HeroController.instance.configs[0].Config // the first Hunter crest names none
            : null;

    private static EnemyHitEffectsProfile HitEffectsOnGet(Func<EnemyHitEffectsProfile, EnemyHitEffectsProfile> orig,
        EnemyHitEffectsProfile self) {
        if (_hitterConfig == null || self.conditionalAlts == null) return orig(self);
        foreach (var alt in self.conditionalAlts) {
            if (alt.HeroConfig == _hitterConfig) return alt.Profile;
        }

        return self;
    }

    private void HitEffectsOnSpawn(
        Action<EnemyHitEffectsProfile, Transform, Vector3, HitInstance, Color?, float> orig, EnemyHitEffectsProfile self,
        Transform spawnPoint, Vector3 offset, HitInstance hit, Color? blood, float blackThread) {
        var before = _hitterConfig;
        _hitterConfig = ByWhom(hit.Source);
        try {
            SpawnHitEffects(orig, self, spawnPoint, offset, hit, blood, blackThread);
        } finally {
            _hitterConfig = before;
        }
    }

    private void SpawnHitEffects(
        Action<EnemyHitEffectsProfile, Transform, Vector3, HitInstance, Color?, float> orig, EnemyHitEffectsProfile self,
        Transform spawnPoint, Vector3 offset, HitInstance hit, Color? blood, float blackThread) {
        if (!ThrowsAlike(spawnPoint) || !spawnPoint.TryGetComponent<HealthManager>(out var health)) {
            orig(self, spawnPoint, offset, hit, blood, blackThread);
            return;
        }

        Throw(HitPieces.Seed(spawnPoint.name, HitPieces.Before ?? health.hp),
            () => orig(self, spawnPoint, offset, hit, blood, blackThread));
    }

    // a sound refused in one game draws no pitch there, so the numbers start again once the sounds are done, and for
    // each kind of piece
    private static void HitEffectsOnVibration(Action<EnemyHitEffectsProfile.ProfileSection> orig,
        EnemyHitEffectsProfile.ProfileSection self) {
        orig(self);
        if (_throw is var (seed, _)) UnityEngine.Random.InitState(seed);
    }

    private static void FlingUtilsOnSpawnAndFling(
        Action<FlingUtils.Config, Transform, Vector3, List<GameObject>, float> orig, FlingUtils.Config config,
        Transform spawnPoint, Vector3 offset, List<GameObject> list, float blackThread) {
        if (_throw is not var (seed, made)) {
            orig(config, spawnPoint, offset, list, blackThread);
            return;
        }

        // the pieces by the throw's own list: the part that bounces comes on later, as its piece lands
        list ??= [];
        var before = list.Count;
        var state = UnityEngine.Random.state;
        UnityEngine.Random.InitState(seed + made + 1);
        orig(config, spawnPoint, offset, list, blackThread);
        UnityEngine.Random.state = state;
        for (var i = before; i < list.Count; i++) {
            // the part that bounces is below the piece
            if (list[i].GetComponentInChildren<ObjectBounce>(true) is { } bounce) HitPieces.Thrown(bounce, seed, made + i - before);
        }

        _throw = (seed, made + 100);
    }

    private void FlingChildrenOnFling(Action<FlingChildrenOnStart> orig, FlingChildrenOnStart self) {
        // the chunks' own group is below the one that bears the dancer's number
        Component thrower = self.transform.parent is { } above && above.name.StartsWith("Death Chunks") ? above : self;
        if (!ThrowsAlike(thrower)) {
            orig(self);
            return;
        }

        var seed = HitPieces.Seed(thrower.name, 0);
        Throw(seed, () => orig(self));
        var pieces = self.GetComponentsInChildren<ObjectBounce>(true);
        for (var i = 0; i < pieces.Length; i++) HitPieces.Thrown(pieces[i], seed, i);
        (_chunks, _slams) = (pieces, 0);
        Logger.Info($"(coop) {thrower.name} thrown at {self.transform.position}, {pieces.Length} pieces: " + string.Join(", ",
            pieces.Select(p => p.TryGetComponent<Rigidbody2D>(out var body) ? $"{p.transform.position} {body.linearVelocity}" : p.name)));
    }

    /// <summary>(coop, 0.7.3) A copy doesn't come back by itself at this player's bench rest (BenchRespawns).</summary>
    private static void RespawnEnemyInSceneOnRespawn(Action<RespawnEnemyInScene> orig, RespawnEnemyInScene self) {
        if (Entity.Entity.AnswersBench(self.gameObject) && !BenchRespawnSeen(self)) orig(self);
    }

    /// <summary>(coop, 0.7.3) Whether a player could see it come back: its home or its body near one (BenchRespawns).</summary>
    private static bool BenchRespawnSeen(RespawnEnemyInScene self) {
        if (self.gameObject.activeInHierarchy || !Entity.BenchRespawns.StaysUnseen()) return false;
        var players = PlayerTargetRegistry.RemotePlayers.Append(HeroController.SilentInstance?.gameObject)
            .Where(p => p != null).Select(p => (p!.transform.position.x, p.transform.position.y)).ToList();
        var root = self.resetDynamic.initialStates[^1];  // itself, taken last
        var home = root.Parent != null ? root.Parent.TransformPoint(root.Position) : root.Position;
        var seen = Entity.BenchRespawns.Seen(players, home.x, home.y) || self.emittedCorpse != null &&
            Entity.BenchRespawns.Seen(players, self.emittedCorpse.transform.position.x, self.emittedCorpse.transform.position.y);
        if (seen) Logger.Info($"(coop) bench rest: {self.name} stays dead, a player is near its home or its body");
        return seen;
    }

    /// <summary>(coop, 0.7.3) A waiting crane is switched on with no drop saved yet, as in the game alone (CraneDrop).</summary>
    private static void EventRegisterOnReceive(Action<EventRegister> orig, EventRegister self) {
        var pd = PlayerData.instance;
        if (self.SubscribedEvent != CraneDrop.DropEvent || pd == null) {
            orig(self);
            return;
        }

        var platform = self.transform.Find("Cannon Platform");
        var arrived = pd.GetFloat(CraneDrop.Progress);
        if (!CraneDrop.Skips(self.SubscribedEvent, self.gameObject.scene.name, platform && platform.gameObject.activeSelf, arrived)) {
            orig(self);
            return;
        }

        pd.SetFloat(CraneDrop.Progress, 0f);
        try {
            orig(self);
        } finally {
            if (pd.GetFloat(CraneDrop.Progress) <= 0f) pd.SetFloat(CraneDrop.Progress, arrived); // the drop sets its own 1
        }
    }

    /// <summary>(coop, 0.7.1 hits) The dead dancer's chunks lying in the room, and the slams since they flew.</summary>
    private static ObjectBounce[] _chunks = [];

    private static int _slams;

    // each chunk's own FSM has just thrown it up at random (its Impact: speed 2 to 5, angle 70 to 110)
    private void EventRegisterOnSend(Action<string, GameObject?> orig, string word, GameObject? except) {
        orig(word, except);
        if (word != HitPieces.Slam || !ThrowsHere || !HitPieces.Alike()) return;
        var seed = HitPieces.Seed("Slam", ++_slams);
        var state = UnityEngine.Random.state;
        for (var i = 0; i < _chunks.Length; i++) {
            if (!_chunks[i] || !_chunks[i].TryGetComponent<Rigidbody2D>(out var body)) continue;
            HitPieces.Thrown(_chunks[i], seed, i);
            UnityEngine.Random.InitState(HitPieces.Bounce(_chunks[i]) ?? seed);
            var speed = UnityEngine.Random.Range(2f, 5f);
            var angle = UnityEngine.Random.Range(70f, 110f) * Mathf.Deg2Rad;
            body.linearVelocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
        }

        UnityEngine.Random.state = state;
    }

    private static readonly AccessTools.FieldRef<RandomAudioClipTable, AudioClip?> PreviousClip =
        AccessTools.FieldRefAccess<RandomAudioClipTable, AudioClip?>("previousClip");

    private static readonly AccessTools.FieldRef<ObjectBounce, float> BounceSpeed =
        AccessTools.FieldRefAccess<ObjectBounce, float>("speed");

    private static readonly AccessTools.FieldRef<RandomAudioClipTable, float[]?> ClipChances =
        AccessTools.FieldRefAccess<RandomAudioClipTable, float[]?>("currentProbabilities");

    private void ObjectBounceOnCollision(Action<ObjectBounce, Collision2D> orig, ObjectBounce self, Collision2D col) {
        // a touch too slow to bounce is not counted: a piece coming to rest has one more or less of them in each game
        if (!ThrowsHere || BounceSpeed(self) < self.speedThreshold || HitPieces.Bounce(self) is not { } seed) {
            orig(self, col);
            return;
        }

        // the clip table never plays its last clip again: one clink in one game only, and every later one had the other's
        // clip (31 of 66 in 2026-12-20_053215-pair4)
        if (self.randomAudioClipTable is { } table && table) {
            PreviousClip(table) = null;
            ClipChances(table) = null;
        }

        var state = UnityEngine.Random.state;
        UnityEngine.Random.InitState(seed);
        try {
            orig(self, col);
        } finally {
            UnityEngine.Random.state = state;
        }
    }

    /// <summary>
    /// (coop, 0.3.21) An enemy's death pickup flung (FlingObject: the Rock Roller corpse's wish item): the other games keep
    /// theirs unflung to follow the scene host's, which its game follows as a flung throw (ThrownComponent).
    /// </summary>
    /// <summary>(coop, 0.3.21) The enemy whose item drop is being flung (HealthManagerSpawnItemDrop), else null.</summary>
    private static (HealthManager Enemy, SavedItem Item)? _dropping;

    /// <summary>
    /// (coop, 0.3.21) An enemy's item drop (a Pilgrim's Pilgrim Rag): another game running it leaves its own roll out,
    /// the scene host's game follows its own (ThrownComponent.SkipsOwnDrop, DropFlung).
    /// </summary>
    private static void HealthManagerSpawnItemDrop(
        Action<HealthManager, SavedItem, int, CollectableItemPickup, Transform, int> orig,
        HealthManager self, SavedItem dropItem, int count, CollectableItemPickup prefab, Transform spawnPoint, int limit) {
        // (0.7.4) a tool's kill leaves its item in every game (QueueToolDrop), and one take counts (BossRule's MorselShare)
        var ready = dropItem is CollectableItemToolDamage && HitKind.CarriesTool();
        if (dropItem != null && !ready && Entity.Component.ThrownComponent.SkipsOwnDrop(self)) {
            Logger.Info($"(coop) Drop {dropItem.name} of {self.name} left out: the scene host's comes");
            return;
        }

        // a stunned corpse drops 1 s after the death, the enemy's object gone and its name with it (0.7.4)
        if (ready) Logger.Info($"(coop) {count} {dropItem!.name} of {(self ? self.name : spawnPoint.name)} out at {spawnPoint.position}");

        _dropping = dropItem != null ? (self, dropItem) : null;
        try {
            orig(self, dropItem!, count, prefab, spawnPoint, limit);
        } finally {
            _dropping = null;
        }
    }

    private static void FlingUtilsFlingObject(Action<FlingUtils.SelfConfig, Transform, Vector3> orig,
        FlingUtils.SelfConfig config, Transform spawnPoint, Vector3 positionOffset) {
        orig(config, spawnPoint, positionOffset);
        // (coop) only an item drop's fling goes out (FlungThrows.SendsFling): money flings stay each game's own
        if (config.Object != null) {
            Entity.Component.ThrownComponent.DropFlung(_dropping?.Enemy, _dropping?.Item, config.Object);
        }
    }

    private static void FlingObjectOnEnter(Action<FlingObject> orig, FlingObject self) {
        var thrower = self.Fsm?.GameObject;
        var flung = self.Fsm != null && self.flungObject != null ? self.Fsm.GetOwnerDefaultTarget(self.flungObject) : null;
        if (Entity.Component.ThrownComponent.SkipsPickupFling(thrower, flung)) {
            self.Finish();
            return;
        }

        orig(self);
        Entity.Component.ThrownComponent.PickupFlung(thrower, flung);
    }

    private static void AudioSourceOnPlay(Action<AudioSource> orig, AudioSource self) {
        orig(self);
        if (self.loop) {
            LoopStarts.Played(self, Time.unscaledTime);
        }
    }

    /// <summary>
    /// Forces <see cref="ChaseObject"/> to consume the enemy-approved multiplayer target before running chase logic.
    /// </summary>
    /// <param name="orig">The original chase method.</param>
    /// <param name="self">The chase action instance.</param>
    private static void OnChaseObjectDoBuzz(Action<ChaseObject> orig, ChaseObject self) {
        ForceApprovedTargetOnFsmAction(self);

        if (self.target?.Value == null) {
            return;
        }

        orig(self);
    }

    /// <summary>
    /// Forces <see cref="ChaseObjectV2"/> to consume the enemy-approved multiplayer target before running chase logic.
    /// </summary>
    /// <param name="orig">The original chase method.</param>
    /// <param name="self">The chase action instance.</param>
    private static void OnChaseObjectV2DoChase(Action<ChaseObjectV2> orig, ChaseObjectV2 self) {
        ForceApprovedTargetOnFsmAction(self);

        if (self.target?.Value == null) {
            return;
        }

        orig(self);
    }

    /// <summary>
    /// Guards <see cref="Crawler.StopCrawling"/> against null-reference failures during destruction or disable.
    /// </summary>
    /// <param name="orig">The original <see cref="Crawler.StopCrawling"/> method.</param>
    /// <param name="self">The crawler instance.</param>
    private static void OnCrawlerStopCrawling(Action<Crawler> orig, Crawler self) {
        try {
            orig(self);
        } catch (NullReferenceException) {
            Logger.Debug("Safely caught NullReferenceException in Crawler.StopCrawling");
        }
    }

    /// <summary>
    /// Clears SetParticleScale's stale body cache after a death effect is detached.
    /// The native method leaves <c>hasParentBody</c> true, so the global callback dereferences the destroyed body.
    /// </summary>
    /// <param name="orig">The original SetParticleScale parent-change method.</param>
    /// <param name="self">The SetParticleScale component instance.</param>
    private static void OnSetParticleScaleParentChanged(Action<MonoBehaviour> orig, MonoBehaviour self) {
        orig(self);

        if (self.transform.parent != null) {
            return;
        }

        SetSetParticleScaleField(self, "parent", null);
        SetSetParticleScaleField(self, "hasParent", false);
        SetSetParticleScaleField(self, "parentBody", null);
        SetSetParticleScaleField(self, "hasParentBody", false);
        SetSetParticleScaleField(self, "unparented", true);
        SetSetParticleScaleField(self, "updated", false);
    }

    /// <summary>
    /// Writes one SetParticleScale lifecycle field when it exists in the current game version.
    /// </summary>
    /// <param name="component">The SetParticleScale instance.</param>
    /// <param name="fieldName">The private field name.</param>
    /// <param name="value">The replacement field value.</param>
    private static void SetSetParticleScaleField(MonoBehaviour component, string fieldName, object? value) {
        var field = component.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
        );
        field?.SetValue(component, value);
    }

    /// <summary>
    /// Guards <c>WalkerV2.StopWalking</c> against null-reference failures during destruction or disable.
    /// </summary>
    /// <param name="orig">The original <c>WalkerV2.StopWalking</c> method.</param>
    /// <param name="self">The walker instance.</param>
    private static void OnWalkerV2StopWalking(Action<WalkerV2> orig, WalkerV2 self) {
        try {
            orig(self);
        } catch (NullReferenceException) {
            Logger.Debug("Safely caught NullReferenceException in WalkerV2.StopWalking");
        }
    }

    /// <summary>
    /// Guards <see cref="Walker.Stop"/> against null-reference failures during destruction or disable.
    /// </summary>
    /// <param name="orig">The original <see cref="Walker.Stop"/> method.</param>
    /// <param name="self">The walker instance.</param>
    /// <param name="reason">The reason movement is being stopped.</param>
    private static void OnWalkerStop(
        Action<Walker, Walker.StopReasons> orig,
        Walker self,
        Walker.StopReasons reason
    ) {
        try {
            orig(self, reason);
        } catch (NullReferenceException) {
            Logger.Debug("Safely caught NullReferenceException in Walker.Stop");
        }
    }

    /// <summary>(coop) Whether a hit source is another player's: under a tracked player that is not this game's hero.</summary>
    private static bool IsRemotePlayerSource(GameObject? source) {
        if (source == null) return false;
        // (coop, 0.7 hits) a replayed landed hit whose hitter has left: another player's hit all the same
        return HealthManagerComponent.IsStandIn(source) || RemotePlayerOf(source) != null;
    }

    /// <summary>(coop) The other player a hit source is under, null for none.</summary>
    private static GameObject? RemotePlayerOf(GameObject? source) {
        if (source == null) return null;
        var root = source.transform.root;
        var hero = HeroController.instance != null ? HeroController.instance.gameObject : null;
        foreach (var player in PlayerTargetRegistry.GetTrackedPlayers()) {
            if (player == null || player == hero) continue;
            if (source.transform.IsChildOf(player.transform) || player.transform.root == root) return player;
        }

        return null;
    }

    /// <summary>(coop, 0.7.4) The switch carried_hits' twin turns off: a hero who hangs under what carries it (a lift, a
    /// boat: the game's HeroPlatformStick) is not found, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CountsCarried() => true;

    /// <summary>
    /// Determines whether a hit source belongs to the local player: the hero or anything under it, whatever carries the hero.
    /// </summary>
    /// <param name="source">The source object stored on a hit or attack object.</param>
    /// <returns>True when the source is local or unknown; otherwise false.</returns>
    private static bool IsLocalHitSource(GameObject? source) {
        if (source == null) return true;
        if (HeroController.SilentInstance is { } hero && hero && source.transform.IsChildOf(hero.transform) && CountsCarried()) {
            return true;
        }

        var rootObject = source.transform.root.gameObject;
        return rootObject.CompareTag("Player") || rootObject.name == "Knight";
    }

    /// <summary>
    /// Determines whether the provided hit instance belongs to the local player.
    /// </summary>
    /// <param name="hitInstance">The hit instance to inspect.</param>
    /// <returns>True when the hit is local or unknown; otherwise false.</returns>
    private static bool IsLocalHitSource(HitInstance hitInstance) {
        return IsLocalHitSource(hitInstance.Source);
    }

    /// <summary>
    /// Gets the best available world position for a hit source.
    /// </summary>
    /// <param name="source">The source object stored on a hit or attack object.</param>
    /// <returns>The place of the other player it is under, otherwise its own (a boat's or a boss scene's is neither) or
    /// zero.</returns>
    private static Vector3 GetHitSourcePosition(GameObject? source) {
        if (source == null) return Vector3.zero;
        var player = RemotePlayerOf(source);
        return player != null ? player.transform.position : source.transform.position;
    }

    /// <summary>
    /// IL hook to change the behaviour of the <see cref="InteractableBase"/> to add a check for whether it is dealing
    /// with the local player.
    /// </summary>
    private void ILInteractableBaseAddInside(ILContext il) {
        try {
            // Create a cursor for this context
            var c = new ILCursor(il);

            var beforeFirstReturnLabel = c.DefineLabel();

            c.GotoNext(
                MoveType.Before,
                i => i.MatchLdarg(1),
                i => i.MatchCallvirt(typeof(Component), "get_gameObject"),
                i => i.MatchCallvirt(typeof(GameObject), "get_layer"),
                i => i.MatchLdcI4(9),
                i => i.MatchBeq(out _)
            );

            c.Emit(OpCodes.Ldarg_1);
            // Emit a delegate that pops the collider argument off the stack and pushes a boolean onto the stack
            // that indicates whether the collider's game object has the tag "Player"
            c.EmitDelegate<Func<Collider2D, bool>>(col => col.gameObject.tag == "Player");

            // Branch if the tag is not "Player" to the pre-defined label, which is before the return
            // In other words, we return if it is not the local player
            c.Emit(OpCodes.Brfalse, beforeFirstReturnLabel);

            // Goto before the next return to mark our label there, so we can branch to it
            c.GotoNext(
                MoveType.Before,
                i => i.MatchRet()
            );

            c.MarkLabel(beforeFirstReturnLabel);
        } catch (Exception e) {
            Logger.Error($"Could not change InteractableBase#AddInside IL:\n{e}");
        }
    }

    /// <summary>
    /// IL hook to change the behaviour of the <see cref="TransitionPoint"/> to add a check for whether it is dealing
    /// with the local player.
    /// </summary>
    private void ILTransitionPointOnTrigger2D(ILContext il) {
        try {
            // Create a cursor for this context
            var c = new ILCursor(il);

            ILLabel? returnLabel = null;

            c.GotoNext(
                MoveType.After,
                i => i.MatchLdarg(1),
                i => i.MatchCallvirt(typeof(Component), "get_gameObject"),
                i => i.MatchCallvirt(typeof(GameObject), "get_layer"),
                i => i.MatchLdcI4(9),
                i => i.MatchBneUn(out returnLabel)
            );

            if (returnLabel == null) {
                Logger.Error($"Could not change TransitionPoint#OnTrigger{{Enter,Stay}}2D IL:\nCould not find label");
                return;
            }

            c.Emit(OpCodes.Ldarg_1);
            // Emit a delegate that pops the collider argument off the stack and pushes a boolean onto the stack
            // that indicates whether the collider's game object has the tag "Player"
            c.EmitDelegate<Func<Collider2D, bool>>(movingObj => movingObj.gameObject.tag == "Player");

            // Branch if the tag is not "Player" to the pre-defined label, which is before the return
            // In other words, we return if it is not the local player
            c.Emit(OpCodes.Brfalse, returnLabel);
        } catch (Exception e) {
            Logger.Error($"Could not change TransitionPoint#OnTrigger{{Enter,Stay}}2D IL:\n{e}");
        }
    }

    /// <summary>
    /// IL hook to change the tink reaction flow so remote player hits do not trigger local-only feedback.
    /// </summary>
    private void TinkEffectOnTriggerEnter2D(ILContext il) {
        try {
            var c = new ILCursor(il);
            c.Emit(OpCodes.Ldarg_1);

            var isLocalPlayer = true;
            c.EmitDelegate<Action<GameObject>>(source => { isLocalPlayer = IsLocalHitSource(source); });

            // Replace the local-hero position with the remote player's root position for spawned tink effects.
            // (coop, 0.7 update) the game's 1.1 build added a bool local before it: the position is local 7, was 6
            c.GotoNext(
                MoveType.After,
                i => i.MatchStloc(7)
            );

            var afterRemotePositionLabel = c.DefineLabel();
            c.EmitDelegate(() => isLocalPlayer);
            c.Emit(OpCodes.Brtrue, afterRemotePositionLabel);
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<GameObject, Vector3>>(GetHitSourcePosition);
            c.Emit(OpCodes.Stloc, 7);
            c.MarkLabel(afterRemotePositionLabel);

            // Skip the camera shake block for remote hits.
            c.GotoNext(
                MoveType.After,
                i => i.MatchLdarg(2),
                i => i.MatchLdloc(1),
                i => i.MatchAnd(),
                i => i.MatchBrfalse(out _)
            );

            // (coop, 0.3.21 Task 8) a remote tink's shake goes ahead while its object shows here (the rule)
            var afterCameraShakeLabel = c.DefineLabel();
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<TinkEffect, bool>>(tink => ShakeView.TinkShakes(
                isLocalPlayer, KeepsLocalHeroOut(), RemoteShakes.Shows(tink), ShakeView.OnlyInView()));
            c.Emit(OpCodes.Brfalse, afterCameraShakeLabel);

            c.GotoNext(
                MoveType.Before,
                i => i.MatchLdloca(14) // (coop, 0.7 update) 13 before the game's 1.1 build
            );

            c.MarkLabel(afterCameraShakeLabel);

            // Skip local recoil feedback for remote hits.
            foreach (var recoilMethod in new[] { "RecoilLeft", "RecoilDown", "RecoilRight" }) {
                c.GotoNext(
                    MoveType.Before,
                    inst => inst.MatchLdloc(4),
                    inst => inst.MatchCallvirt(typeof(HeroController), recoilMethod)
                );

                var afterRecoilLabel = c.DefineLabel();
                c.EmitDelegate(() => isLocalPlayer || !KeepsLocalHeroOut());
                c.Emit(OpCodes.Brfalse, afterRecoilLabel);
                c.GotoNext(
                    MoveType.After,
                    inst => inst.MatchLdloc(4),
                    inst => inst.MatchCallvirt(typeof(HeroController), recoilMethod)
                );
                c.MarkLabel(afterRecoilLabel);
            }

            // Skip the optional FSM event for remote hits.
            c.GotoNext(
                MoveType.Before,
                i => i.MatchLdarg(0),
                i => i.MatchLdfld(typeof(TinkEffect), "sendFSMEvent"),
                i => i.MatchBrfalse(out _),
                i => i.MatchLdarg(0),
                i => i.MatchLdfld(typeof(TinkEffect), "fsm"),
                i => i.MatchCall(typeof(UnityEngine.Object), "op_Implicit"),
                i => i.MatchBrfalse(out _)
            );

            var afterSendEventLabel = c.DefineLabel();
            c.EmitDelegate(() => isLocalPlayer);
            c.Emit(OpCodes.Brfalse, afterSendEventLabel);
            c.GotoNext(
                MoveType.After,
                i => i.MatchLdarg(0),
                i => i.MatchLdfld(typeof(TinkEffect), "fsm"),
                i => i.MatchLdarg(0),
                i => i.MatchLdfld(typeof(TinkEffect), "FSMEvent"),
                i => i.MatchCallvirt(typeof(PlayMakerFSM), "SendEvent")
            );
            c.MarkLabel(afterSendEventLabel);
        } catch (Exception e) {
            Logger.Error($"Could not change TinkEffect#OnTriggerEnter2D IL:\n{e}");
        }
    }

    private void HealthManagerOnInvincible(ILContext il) {
        try {
            var c = new ILCursor(il);
            c.Emit(OpCodes.Ldarg_1);

            var isLocalPlayer = true;
            c.EmitDelegate<Action<HitInstance>>(hitInstance => { isLocalPlayer = IsLocalHitSource(hitInstance); });

            // Skip the local recoil and blocked-hit shake for remote hits.
            c.GotoNext(
                MoveType.Before,
                i => i.MatchLdarg(0),
                i => i.MatchLdfld(typeof(HealthManager), "preventInvincibleShake"),
                i => i.MatchBrtrue(out _)
            );

            var afterLocalFeedbackLabel = c.DefineLabel();
            c.EmitDelegate(() => isLocalPlayer);
            c.Emit(OpCodes.Brfalse, afterLocalFeedbackLabel);

            c.GotoNext(
                MoveType.Before,
                i => i.MatchLdarg(0),
                i => i.MatchLdfld(typeof(HealthManager), "boxCollider"),
                i => i.MatchStloc(6)
            );

            c.MarkLabel(afterLocalFeedbackLabel);
        } catch (Exception e) {
            Logger.Error($"Could not change HealthManager#OnInvincible IL:\n{e}");
        }
    }

    /// <summary>
    /// (coop) HardLandEffect.OnEnable sends its camera shake through HardLanding.Shake, which leaves it out while a
    /// copy's hard landing effect is spawned: the game alone shakes only for its own hero.
    /// </summary>
    private static void HardLandEffectOnEnable(ILContext il) {
        try {
            var c = new ILCursor(il);
            c.GotoNext(
                MoveType.After,
                i => i.MatchLdstr("AverageShake"),
                i => i.MatchCallvirt<PlayMakerFSM>(nameof(PlayMakerFSM.SendEvent))
            );
            c.Index--;
            c.Remove();
            c.EmitDelegate<Action<PlayMakerFSM, string>>(HardLanding.Shake);
        } catch (Exception e) {
            Logger.Error($"Could not change HardLandEffect#OnEnable IL:\n{e}");
        }
    }

    /// <summary>
    /// IL Hook to modify the behaviour of the TakeDamage method in HealthManager. This modification adds a
    /// conditional branch in case the nail swing from the HitInstance was from a remote player to ensure that
    /// soul is not gained for remote hits.
    /// </summary>
    private void HealthManagerOnTakeDamage(ILContext il) {
        try {
            var c = new ILCursor(il);

            // Remote hits must not grant the local player silk or reaper payouts.
            ILLabel? targetLabel = null;
            c.GotoNext(
                MoveType.Before,
                i => i.MatchLdarg(0),
                i => i.MatchLdfld(typeof(HealthManager), "enemyType"),
                i => i.MatchLdcI4(3),
                i => i.MatchBeq(out targetLabel)
            );

            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<HitInstance, bool>>(hitInstance => !IsLocalHitSource(hitInstance));
            c.Emit(OpCodes.Brtrue, targetLabel);
        } catch (Exception e) {
            Logger.Error($"Could not change HealthManager#TakeDamage IL:\n{e}");
        }
    }

    /// <summary>
    /// Hook for the 'DoMethodCall' method in the 'CallMethodProper' FSM action. This is used for the Crystal Shot
    /// game object to ensure that knockback is not applied to the local player if a remote player hits the crystal.
    /// </summary>
    /// <summary>
    /// (coop) Notes the hit's source and whether it is a first hit while the hit runs, for its stun.
    /// </summary>
    /// <summary>
    /// (coop, 0.3.21 Task 8) A remote attack's buffered hits on enemies and objects: each counts as the other player's
    /// hit while it is applied, so the camera shakes it sets off here keep to the rule.
    /// </summary>
    private static void DamageEnemiesOnProcessDamageBuffer(Action<DamageEnemies> orig, DamageEnemies self) {
        // (coop, 0.7 hits) a copy's damage passes props by: the scene host's game sends its originals' prop hits
        // (PropHits), as each copy runs about 0.05 s behind and swept props its original missed
        var buffer = self ? CurrentDamageBuffer(self) : null;
        if (buffer is { Count: > 0 } && PropHits.IsCopy(self)) {
            buffer.RemoveAll(r => PropShare.CopyPasses(true, PropHits.IsProp(r.Responder)));
        }

        var props = buffer is { Count: > 0 } && PropHits.HasSender(self)
            ? buffer.FindAll(r => PropHits.IsProp(r.Responder))
            : null;

        // (coop) a followed copy's damage (StageBreaks): props, HitResponses and the water's cut only, the scene host's
        // game hits the enemies
        if (self && Entity.Component.ThrownComponent.CopyBreakers.Contains(self)) {
            CurrentDamageBuffer(self)?.RemoveAll(r => !Entity.Component.StageBreaks.Keeps(
                true, r.Responder is Breakable, r.Responder is global::HitResponse,
                Entity.Component.StageBreaks.Cuts(
                    r.Responder is ReceivedDamageProxy water && water && water.gameObject.LocateMyFSM("Cut Effect") != null,
                    r.Hit.AttackType is AttackTypes.Lightning or AttackTypes.LightningBlue || r.Hit.ZapDamageTicks > 0)));
        }

        // (coop, 0.7 looks) another player's attack only: an enemy's or a boss's shakes as in the game alone
        var remote = self && ShakeView.Counts(!IsLocalHitSource(self.gameObject),
            IsRemotePlayerSource(self.gameObject) || RemoteAttackComponent.IsRemoteAttack(self.gameObject),
            ShakeView.OnlyPlayers());
        if (remote) RemoteShakes.Begin();
        try {
            orig(self);
        } finally {
            if (remote) RemoteShakes.End();
        }

        if (props is { Count: > 0 }) PropHits.Send(self, props);
    }

    /// <summary>
    /// (coop, 0.7 hits) A breaker's instant break (BreakableBreaker): a copy's passes the prop by, and the scene host's
    /// original's is sent when it broke the prop (Looks: the follower's Skull King(Clone)/Breaker broke Bonetown's
    /// moss_ball_break (5) 3.3 s before the runner's game did). A sent break comes here with no breaker.
    /// </summary>
    private static void BreakableOnBreakFromBreaker(Action<Breakable, BreakableBreaker> orig, Breakable self,
        BreakableBreaker breaker) {
        if (breaker && self && PropHits.IsCopy(breaker) && PropShare.CopyPasses(true, true)) return;
        var was = self && self.IsBroken;
        orig(self, breaker);
        if (breaker && self && !was && self.IsBroken && PropHits.HasSender(breaker)) {
            PropHits.SendBreaker(breaker, self, true);
        }
    }

    /// <summary>
    /// (coop, 0.7 looks, fix 4(b)) A room FSM's collision event (its tag test, then Fsm.Event): when it moved the FSM and
    /// the body was the scene host's original's, the break is sent (PropHits.SendCollision): Moorwing's sickle broke
    /// Greymoor_05's greymoor_breakable_plat in the host's game only (015624), where the friend's game had no sickle
    /// there and a followed copy gets no contact.
    /// </summary>
    private static void Collision2dEventOnEnter(Action<HutongGames.PlayMaker.Actions.Collision2dEvent, Collision2D> orig,
        HutongGames.PlayMaker.Actions.Collision2dEvent self, Collision2D collision) {
        var fsm = self.Fsm;
        var from = fsm?.ActiveStateName;
        orig(self, collision);
        PropHits.SendCollision(collision, fsm, from, self.sendEvent, self.collideTag?.Value);
    }

    /// <summary>(coop, 0.7 looks, fix 4(b)) The layer variant (Greymoor_08's grey_wood_chain_plat_mid_breakable).</summary>
    private static void Collision2dEventLayerOnEnter(
        Action<HutongGames.PlayMaker.Actions.Collision2dEventLayer, Collision2D> orig,
        HutongGames.PlayMaker.Actions.Collision2dEventLayer self, Collision2D collision) {
        var fsm = self.Fsm;
        // (coop, 0.7.1 sounds B) the Ant Queen's sickle: a followed copy thunks when the host's does (ThunkFollow)
        if (ThrownComponent.SkipsOwnTouch(fsm)) return;
        var from = fsm?.ActiveStateName;
        orig(self, collision);
        PropHits.SendCollision(collision, fsm, from, self.sendEvent, self.collideTag?.Value);
    }

    /// <summary>(coop, 0.7 hits) A breaker's hit (BreakableBreaker that does not break at once), as its break.</summary>
    private static void BreakableOnHitFromBreaker(Action<Breakable, BreakableBreaker> orig, Breakable self,
        BreakableBreaker breaker) {
        if (breaker && self && PropHits.IsCopy(breaker) && PropShare.CopyPasses(true, true)) return;
        orig(self, breaker);
        if (breaker && self && !ImmuneToBreaker(self) && PropHits.HasSender(breaker)) {
            PropHits.SendBreaker(breaker, self, false);
        }
    }

    /// <summary>
    /// (coop, 0.7 sounds B) A body touched a hanging chain's or rag's link (its touch sound, PlayChainSound): a copy's
    /// body passes the link by (no sound, the links not let go), and the scene host's original's touch is sent
    /// (ChainTouches; Moorwing's copy rang Greymoor_08's rags in the friend's game only).
    /// </summary>
    private static void ChainLinkOnCollisionEnter2D(Action<ChainLinkInteraction, Collision2D> orig,
        ChainLinkInteraction self, Collision2D collision) {
        var other = collision != null ? collision.collider : null;
        var chain = self ? self.Chain : null;
        if (other && chain && ChainTouches.CopyPasses(PropHits.IsCopyBody(other!))) return;
        orig(self, collision!);
        if (other && chain && PropHits.HasSender(other!)) {
            PropHits.SendChainTouch(other!, self, chain!, collision!.GetSafeContact().Point);
        }
    }

    /// <summary>(coop, 0.7 sounds A) The scene host's followed damager whose terrain contact runs now, with it.</summary>
    private static (DamageHero Damager, Collision2D Collision, DamageHeroComponent Of, int Box)? _thunking;

    /// <summary>
    /// (coop, 0.7 sounds A; 2026-12-09) A damager touched terrain (its thunk: the effect, sword_terrain_temp
    /// and the enemy's recoil). A followed enemy's copy in another game makes none (noTerrainThunk while it runs: its
    /// place is the scene host's, sent); the scene host's original's thunk is counted (TerrainThunkCondition below) and
    /// sent (DamageHeroComponent, ThunkCounts). Any other damager, and the clash with a hero's nail, as before.
    /// </summary>
    private static void DamageHeroOnCollisionEnter2D(Action<DamageHero, Collision2D> orig, DamageHero self,
        Collision2D collision) {
        if (!ThunkCounts.Sent() || DamageHeroComponent.BoxOf(self) is not { } box) {
            orig(self, collision);
            return;
        }

        if (box.Of.IsControlled) {
            var was = self.noTerrainThunk;
            self.noTerrainThunk = true;
            try {
                orig(self, collision);
            } finally {
                self.noTerrainThunk = was;
            }

            return;
        }

        _thunking = box.Original ? (self, collision, box.Of, box.Box) : null;
        try {
            orig(self, collision);
        } finally {
            _thunking = null;
        }
    }

    /// <summary>(0.7 sounds A, NOTES 2146) TakenClips first: a takeover's clip asked for again replays from frame 0.</summary>
    private static void PlayWithEventsOnDoPlay(Action<Tk2dPlayAnimationWithEvents> orig, Tk2dPlayAnimationWithEvents self) {
        TakenClips.BeforePlay(self);
        orig(self);
    }

    /// <summary>(coop, 0.7 sounds A) The game's last test before it spawns a damager's thunk; the thunk spawns when it
    /// passes and the touched collider thunks (TerrainThunkUtils.GetThunkProperties: every contact of one collision is
    /// that collider's).</summary>
    private static bool DamageHeroOnTerrainThunkCondition(Func<DamageHero, TerrainThunkUtils.TerrainThunkConditionArgs, bool> orig,
        DamageHero self, TerrainThunkUtils.TerrainThunkConditionArgs args) {
        var passes = orig(self, args);
        if (passes && _thunking is { } t && t.Damager == self && t.Collision.collider) {
            var recoil = true;
            TerrainThunkUtils.GetThunkProperties(t.Collision.collider.gameObject, out var thunks, ref recoil);
            if (thunks) t.Of.Thunked(t.Box, args.ThunkPos);
        }

        return passes;
    }

    private static readonly AccessTools.FieldRef<Breakable, bool> ImmuneToBreaker =
        AccessTools.FieldRefAccess<Breakable, bool>("immuneToBreakableBreaker");

    private static readonly AccessTools.FieldRef<DamageEnemies, List<DamageEnemies.HitResponse>> CurrentDamageBufferRef =
        AccessTools.FieldRefAccess<DamageEnemies, List<DamageEnemies.HitResponse>>("currentDamageBuffer");

    /// <summary>(coop) A damager's targets this frame, before ProcessDamageBuffer hits them.</summary>
    private static List<DamageEnemies.HitResponse>? CurrentDamageBuffer(DamageEnemies self) =>
        CurrentDamageBufferRef(self);

    /// <summary>(coop, 0.7.1 looks) The freeze of a double hit's burst: another player's, shown here, stops no time.</summary>
    private static void FreezeMomentOnEnableOnDoFreeze(Action<FreezeMomentOnEnable> orig, FreezeMomentOnEnable self) {
        if (Animation.Effects.HitBurstEffect.IsCopysShake(self) && HitBurst.KeepsActsHome()) return;
        orig(self);
    }

    /// <summary>
    /// (coop, 0.3.21 Task 8) A camera shake goes ahead unless a remote player's hit set it off and its source does not
    /// show on this screen (<see cref="ShakeView.Shakes"/>).
    /// </summary>
    private static void CameraShakeManagerOnDoShake(
        Action<CameraShakeManager, ICameraShake, UnityEngine.Object, bool, bool, bool> orig,
        CameraShakeManager self, ICameraShake shake, UnityEngine.Object source, bool doFreeze, bool vibrate,
        bool sendWorldForce
    ) {
        // (coop, 0.7.1) another player's thrown tool shown here goes by the same rule, and stops no time
        var copy = (bool) RemoteToolCopy.Of(source);
        doFreeze &= !copy;
        // (coop, 0.7.1 looks) another player's hit burst or hazard death shown here: its shake is that player's alone
        if (Animation.Effects.HitBurstEffect.IsCopysShake(source) && HitBurst.KeepsShakesHome()) {
            Logger.Info($"(coop) a copy's hit shake left out: {RemoteShakes.Described(shake, source)}");
            return;
        }

        if ((RemoteShakes.InRemoteHit || copy) && !ShakeView.Shakes(true, RemoteShakes.Shows(source), ShakeView.OnlyInView())) {
            Logger.Info($"(coop) a remote hit's shake left out, its source not shown here: {RemoteShakes.Described(shake, source)}");
            return;
        }

        orig(self, shake, source, doFreeze, vibrate, sendWorldForce);
    }

    /// <summary>
    /// (coop, 0.7.4) A late hit left on an enemy (the Claw Mirror's two, after its flash) takes health only in the game of
    /// the player who dealt it, as the hit before it (<see cref="HealthManagerOnTakeDamageOnlyLanded"/>); it still shows.
    /// </summary>
    private static void HealthManagerOnApplyExtraDamage(
        Action<HealthManager, HitInstance> orig, HealthManager self, HitInstance hitInstance
    ) {
        if (RemoteAttackComponent.IsRemoteAttack(hitInstance.Source)) return;
        orig(self, hitInstance);
    }

    private static bool HealthManagerOnApplyTagDamage(
        Func<HealthManager, DamageTag.DamageTagInstance, bool> orig,
        HealthManager self,
        DamageTag.DamageTagInstance tick
    ) {
        HealthManagerComponent.NoteOwnTick(self);
        return orig(self, tick);
    }

    private IHitResponder.HitResponse HealthManagerOnHit(
        Func<HealthManager, HitInstance, IHitResponder.HitResponse> orig,
        HealthManager self,
        HitInstance hitInstance
    ) {
        var (source, first) = (_hitSource, _hitIsFirst);
        _hitSource = hitInstance.Source;
        _hitIsFirst = hitInstance.IsFirstHit;
        // (coop) its kind goes with the drop it makes: the hero's, and the world's (the lava), not another player's.
        // Noted before the hit, as a killing hit's drop is sent from its Die within it, and put back after if it took no
        // health (HitNotes: a blast the enemy ignores took the slash's kind in that frame)
        var local = IsLocalHitSource(hitInstance);
        var remote = IsRemotePlayerSource(hitInstance.Source);
        var replaced = HitNotes.Notes(local, remote, true) ? HealthManagerComponent.NoteOwnHit(self, hitInstance) : null;
        var hp = self.hp;
        // (coop) a world object's hit: a copy shows no block of its own (its timer set, as just after one), and the scene
        // host's game sends the block it shows (BlockedHits: Bone_09's Dock Flyer blocking a DF Lava Rock)
        var world = BlockedHits.World(local, remote, hitInstance.IsHeroDamage);
        var tink = self.tinkTimer;
        // (0.3.22) and another player's hit: its block is the hitter's game's, sent (BlockedHits.SendsPlayer)
        var leavesOut = BlockedHits.LeavesOut(HealthManagerComponent.FollowsHost(self), world) ||
                        BlockedHits.LeavesOutPlayer(remote);
        if (leavesOut) self.tinkTimer = 1f;
        if (HealthManagerComponent.LogsHealth) {
            Logger.Debug($"(coop) hit: {self.name} from {PathOf(hitInstance.Source)}, first {hitInstance.IsFirstHit}, " +
                         $"frame {Time.frameCount}");
        }

        IHitResponder.HitResponse response = IHitResponder.Response.None;
        try {
            response = orig(self, hitInstance);
            return response;
        } finally {
            (_hitSource, _hitIsFirst) = (source, first);
            if (replaced is { } note && !HitNotes.Notes(local, remote, self.hp < hp)) {
                HealthManagerComponent.PutBackOwnHit(self, note);
            }

            var blocked = response.response == IHitResponder.Response.Invincible && !self.PreventInvincibleEffect;
            if (leavesOut) {
                self.tinkTimer = tink;
                if (blocked && HealthManagerComponent.LogsHealth) {
                    Logger.Debug($"(coop) block left out: {self.name}, frame {Time.frameCount}");
                }
            } else if (BlockedHits.Sends(HealthManagerComponent.HostsHits(self), world, blocked, tink, self.tinkTimer) ||
                       BlockedHits.SendsPlayer(local, blocked, tink, self.tinkTimer)) {
                HealthManagerComponent.SendBlockedHit(self, hitInstance);
            }
        }
    }

    /// <summary>
    /// (coop) A copied swing stuns an enemy at most once, however many of its first hits land on it
    /// (<see cref="RemoteStuns"/>): each of its hits still plays and has its health put back, only a second stun is
    /// left out. In the combined 0.3.15 gate the friend's copied swing hit Mossbone Mother twice in one frame in the
    /// scene host's game, and she staggered one friend hit early.
    /// </summary>
    private void HealthManagerOnApplyStunDamage(Action<HealthManager, float> orig, HealthManager self, float stunDamage) {
        var swing = _hitIsFirst && _hitSource != null ? SwingOf(_hitSource) : null;
        var applied = swing == null || !OnceASwing() ||
                      RemoteStuns.Seen.First(self.GetInstanceID(), swing.GetInstanceID(), Time.unscaledTimeAsDouble);
        if (HealthManagerComponent.LogsHealth) {
            Logger.Debug($"(coop) stun: {self.name} {stunDamage} from {PathOf(_hitSource)}, first {_hitIsFirst}, " +
                         $"frame {Time.frameCount}, swing {(swing != null ? swing.GetInstanceID() : 0)}, " +
                         (applied ? "applied" : "left out"));
        }

        if (applied) {
            orig(self, stunDamage);
            if (_hitSource != null && SwingOf(_hitSource) == null) {
                HealthManagerComponent.AddOwnStun(self, stunDamage);  // this game's own hit: sent with its health change
            }
        }
    }

    /// <summary>
    /// (coop) In the scene host's game a copied swing no longer runs the damage branch (damage, stun, flash and sound) on
    /// an enemy whose health comes from the other players' games: each of their landed hits plays here instead, at once
    /// and with the stun it had there (HealthManagerComponent.PlayMissedHits). A blocked or invincible hit is answered in
    /// HealthManager.Hit before this, so Lace's Counter Stance still counters a copied swing. In the combined 0.3.15 gates
    /// copied swings stunned where the friend's swing had missed or been parried and missed where it had landed, so
    /// Mossbone Mother staggered a friend hit early, and the Bone Flyer Giant played 19 hit sounds for 15 hits.
    /// </summary>
    private void HealthManagerOnTakeDamageOnlyLanded(
        Action<HealthManager, HitInstance> orig, HealthManager self, HitInstance hitInstance
    ) {
        // (coop) and, B's mirror, in a game that follows the scene host, on its copy of the enemy
        if (OnlyLandedHits() && hitInstance.Source != null && SwingOf(hitInstance.Source) != null &&
            HealthManagerComponent.ShowsLandedHits(self)) {
            return;
        }

        // (coop, 0.3.23 K16) a world object's hit on this game's copy: the scene host's game applies it to the original
        // and its drop comes here (WorldDamage: a Sand Centipede took the Coral Judge's health twice)
        var world = BlockedHits.World(IsLocalHitSource(hitInstance), IsRemotePlayerSource(hitInstance.Source),
            hitInstance.IsHeroDamage);
        if (!WorldDamage.Applies(HealthManagerComponent.FollowsHost(self), world)) {
            if (HealthManagerComponent.LogsHealth) {
                Logger.Debug($"(coop) world hit left out: {self.name} from {PathOf(hitInstance.Source)}, frame {Time.frameCount}");
            }

            return;
        }

        orig(self, hitInstance);
        if (self.hp <= 0 && !self.isDead && HealthManagerComponent.FollowsHost(self)) {
            KillSounds.Seen.Killed(self.GetInstanceID(), Time.unscaledTimeAsDouble);  // it dies on the host's word
        }
    }

    /// <summary>
    /// (coop) The game's per-clip limit on its one-shot sounds (hits, deaths), which also hears what each played for
    /// <see cref="KillSounds"/>: a copy's death on the scene host's word leaves out what its killing hit played here.
    /// </summary>
    private static bool AudioEventManagerOnTryPlayAudioClip(
        Func<AudioClip, AudioSource, Vector3, bool> orig, AudioClip clip, AudioSource prefab, Vector3 position
    ) {
        if (clip != null && KillSounds.Seen.Repeats(clip.GetInstanceID())) return false;
        var played = orig(clip, prefab, position);
        if (played && clip != null) KillSounds.Seen.Played(clip.GetInstanceID(), Time.unscaledTimeAsDouble);
        return played;
    }

    /// <summary>(coop) Whether another player's hits on an enemy this game runs come only from its game's landed hits.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    internal static bool OnlyLandedHits() => true;

    /// <summary>(coop) An object's path in its scene, or "none", for the test-only health log.</summary>
    private static string PathOf(GameObject? go) {
        if (go == null) {
            return "none";
        }

        var path = go.name;
        for (var t = go.transform.parent; t != null; t = t.parent) {
            path = $"{t.name}/{path}";
        }

        return path;
    }

    /// <summary>The remote player's attack a hit's source belongs to (it or a parent with a RemoteAttackComponent).</summary>
    private static GameObject? SwingOf(GameObject source) {
        var attack = source.GetComponentInParent<RemoteAttackComponent>(true);
        return attack != null ? attack.gameObject : null;
    }

    /// <summary>(coop) Whether a copied swing stuns each enemy once.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool OnceASwing() => true;

    private void CallMethodProperOnDoMethodCall(
        Action<CallMethodProper> orig,
        CallMethodProper self
    ) {
        // If the 'behaviour' and 'methodName' strings do not match, we execute the original method and return
        if (self.behaviour.Value != "HeroController" ||
            self.methodName.Value != "RecoilLeft" &&
            self.methodName.Value != "RecoilRight" &&
            self.methodName.Value != "RecoilDown" &&
            self.methodName.Value != "Bounce"
           ) {
            orig(self);
            return;
        }

        // If the state does not match, we return as well
        if (!self.State.Name.StartsWith("No Box ") && !self.State.Name.StartsWith("Blocked ")) {
            orig(self);
            return;
        }

        Transform attacks;

        // Find either the 'Damager' or the 'Collider' game object from the FSM variables, and check up the hierarchy.
        // If it matches the local player's object, then we know it was the local player's slash and not a remote
        // player's slash
        var damager = self.Fsm.Variables.FindFsmGameObject("Damager");
        var collider = self.Fsm.Variables.FindFsmGameObject("Collider");
        if (damager != null && damager.Value != null) {
            attacks = damager.Value.transform.parent;
        } else if (collider != null && collider.Value != null && collider.Value.transform.parent != null) {
            attacks = collider.Value.transform.parent.parent;
        } else {
            orig(self);
            return;
        }

        if (attacks == null) {
            orig(self);
            return;
        }

        var knight = attacks.parent;
        if (knight == null) {
            orig(self);
            return;
        }

        if (knight.name.Equals("Knight")) {
            orig(self);
        }
    }

    /// <summary>
    /// Hook for the 'IsInApplicableGameState' method in 'CameraLockArea'. This is used to add a check
    /// for being in the pause menu and connected to a server. Otherwise, the camera will sometimes not lock while
    /// in the pause menu during host transfers.
    /// </summary>
    private bool CameraLockAreaOnIsInApplicableGameState(Func<bool> orig) {
        try {
            if (_netClient.IsConnected && PauseManager.IsMultiplayerPauseMenuOpen) {
                return true;
            }

            return orig();
        } catch (Exception e) {
            Logger.Error($"Could not change CameraLockArea#IsInApplicableGameState hook: \n{e}");
            return orig();
        }
    }

    /// <summary>
    /// Hook to add a tag include to the <see cref="TrackTriggerObjects"/> of <see cref="CameraLockArea"/> to ensure
    /// that it only triggers on the local player.
    /// </summary>
    private void OnCameraLockAreaAwake(CameraLockArea cameraLockArea) {
        cameraLockArea.tagIncludeList ??= [];
        cameraLockArea.tagIncludeList.Add("Player");
    }

    /// <summary>
    /// Hook for <see cref="DamageEnemies"/>.<see cref="DamageEnemies.LateFixedUpdate"/>, which is where a damager
    /// evaluates its collisions and calls <see cref="IHitResponder.Hit"/> on everything it hit.
    /// <para>
    /// Interactable objects that knock the player back when hit (such as the bounce pods in Greymoor, levers and
    /// anything with a <see cref="TinkEffect"/>) do so by calling into <see cref="HeroController.instance"/>
    /// directly, because in a single player game the only thing that can hit them is the local player. Remote
    /// players' attacks are replicated locally, so without this patch a remote player hitting such an object knocks
    /// the local player back as well. While a remote player's damager is being processed, we therefore suppress the
    /// knockback that would be applied to the local player.
    /// </para>
    /// </summary>
    private void DamageEnemiesOnLateFixedUpdate(Action<DamageEnemies> orig, DamageEnemies self) {
        if (!RemoteAttackComponent.IsRemoteAttack(self.gameObject)) {
            orig(self);
            return;
        }

        // Store the previous value instead of resetting to false, since damagers can be processed nested
        var lastSuppress = _suppressHeroKnockback;
        _suppressHeroKnockback = KeepsLocalHeroOut();

        try {
            orig(self);
        } finally {
            _suppressHeroKnockback = lastSuppress;
        }
    }

    /// <summary>
    /// Hook for <see cref="HeroController"/>.<see cref="HeroController.CanRecoil"/> to prevent the local player from
    /// recoiling horizontally while a remote player's attack is being processed. This is the single check that all
    /// horizontal recoil methods of <see cref="HeroController"/> go through, so patching it here also prevents the
    /// side effects of those methods, such as cancelling the local player's attack.
    /// </summary>
    private bool HeroControllerOnCanRecoil(Func<HeroController, bool> orig, HeroController self) {
        if (_suppressHeroKnockback) {
            return false;
        }

        return orig(self);
    }

    /// <summary>
    /// Hook for <see cref="HeroController"/>.<see cref="HeroController.RecoilDown"/> to prevent the local player from
    /// being pushed down while a remote player's attack is being processed. Downwards recoil does not go through
    /// <see cref="HeroController.CanRecoil"/>, so it needs its own patch.
    /// </summary>
    private static readonly FieldInfo? TiltDropRoutine =
        typeof(TiltPlat).GetField("dropRoutine", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>A landing of this game's hero on a tilting platform: its body ran (a new drop) for her collider.</summary>
    private static void TiltPlatOnCollisionEnter2D(Action<TiltPlat, Collision2D> orig, TiltPlat self, Collision2D other) {
        var before = TiltDropRoutine?.GetValue(self);
        orig(self, other);
        var hero = HeroController.SilentInstance;
        if (hero != null && other.gameObject == hero.gameObject && !ReferenceEquals(before, TiltDropRoutine?.GetValue(self))) {
            RemoteTouches.HeroLandedOnTilt();
        }
    }

    private static readonly FieldInfo? DustRunning =
        typeof(DustyPlatform).GetField("isRunning", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>A dirt fall of a dusty platform for this game's hero or (0.3.22) a live enemy of this game's: its body
    /// ran (isRunning set) for that collider (DustSpots.Sends).</summary>
    private static void DustyPlatformOnCollisionEnter2D(
        Action<DustyPlatform, Collision2D> orig,
        DustyPlatform self,
        Collision2D other
    ) {
        var before = DustRunning?.GetValue(self) is true;
        orig(self, other);
        if (before || DustRunning?.GetValue(self) is not true || other == null) return;
        var hero = HeroController.SilentInstance;
        var enemy = other.gameObject.GetComponentInParent<HealthManager>();
        if (DustSpots.Sends(hero != null && other.gameObject == hero.gameObject, enemy != null && !enemy.GetIsDead())) {
            RemoteTouches.HeroLandedOnDust(self.transform.position);
        }
    }

    /// <summary>
    /// A collider met or left a bone segment: an enemy copy's own touch is passed by (its original's game sends its
    /// presses); an enemy original's begun or ended touch goes to its Entity to send (CopyPresses).
    /// </summary>
    private static void BoneSegmentOnTrigger(Action<BoneSegment, Collider2D> orig, BoneSegment self, Collider2D other) {
        if (CopyPresses.Bypass || other == null) {
            orig(self, other);
            return;
        }

        if (CopyPresses.Holds(other)) return;
        var root = CopyPresses.RootOf(other);
        var before = root != null ? CopyPresses.Count(self, root) : 0;
        orig(self, other);
        if (root != null) CopyPresses.Touched(self, root, before);
    }

    private static void HeroControllerOnSoftLanding(Action<HeroController> orig, HeroController self) {
        SSMP.Animation.Effects.Movement.Landing.SoftLanded();
        orig(self);
    }

    private void HeroControllerOnRecoilDown(Action<HeroController> orig, HeroController self) {
        if (_suppressHeroKnockback) {
            return;
        }

        orig(self);
    }

    /// <summary>
    /// Hook for the <see cref="IHitResponder.Hit"/> implementation of <see cref="BouncePod"/> and
    /// <see cref="BounceBalloon"/> to ignore hits from remote players entirely. Both of these fling the local player
    /// away from a downwards hit after a delay: the pod through a static queue that is handled in a later frame and
    /// the balloon through a coroutine. That happens outside the scope in which
    /// <see cref="DamageEnemiesOnLateFixedUpdate"/> suppresses knockback, so it has to be prevented here instead.
    /// </summary>
    private IHitResponder.HitResponse IgnoreRemoteHit<T>(
        Func<T, HitInstance, IHitResponder.HitResponse> orig,
        T self,
        HitInstance damageInstance
    ) where T : IHitResponder {
        if (RemoteAttackComponent.IsRemoteAttack(damageInstance.Source)) {
            return IHitResponder.Response.None;
        }

        return orig(self, damageInstance);
    }

    /// <summary>
    /// (coop, 0.3.23) A struck thing's hit (a BreakableHolder or a RosaryCache: each saves its hit count): a world object's
    /// hit (an enemy's falling rock) counts only in the game that runs the room, which sends it; here, a following game,
    /// its own copy of the rock lands its own way (<see cref="PersistentApply.SkipsHit"/>). The hits RosaryHits plays
    /// for an arriving value strike from the thing itself, so they always count.
    /// </summary>
    private IHitResponder.HitResponse StruckThingOnHit<T>(
        Func<T, HitInstance, IHitResponder.HitResponse> orig,
        T self,
        HitInstance damageInstance
    ) where T : Component, IHitResponder {
        var remote = IsRemotePlayerSource(damageInstance.Source) || RemoteAttackComponent.IsRemoteAttack(damageInstance.Source);
        // (0.7.1) a rosary string's hit this game already paid from its count
        if (PaidHits.Strings.TryGetValue(self, out var paid) && paid.LeavesOut(remote, Time.unscaledTime)) {
            Logger.Info($"(coop) {self.name}: a hit already paid from its count, left out");
            return IHitResponder.Response.None;
        }

        var world = damageInstance.Source != self.gameObject && BlockedHits.World(
            IsLocalHitSource(damageInstance), IsRemotePlayerSource(damageInstance.Source), damageInstance.IsHeroDamage
        );
        var sceneHost = _entityManagerInstance?.IsSceneHost ?? false;
        return PersistentApply.SkipsHit(world, sceneHost, !_netClient.IsConnected)
            ? IHitResponder.Response.None
            : orig(self, damageInstance);
    }

    /// <summary>
    /// (coop, 0.7 looks) A Geo Rock's hit that is not this player's own (another player's copied swing, a world object's)
    /// is left out when this game's rock already played and paid it from its count (<see cref="GeoRockHold.LeavesOut"/>).
    /// </summary>
    private static IHitResponder.HitResponse ReceivedDamageOnHit(
        Func<HutongGames.PlayMaker.Actions.ReceivedDamageBase, HitInstance, IHitResponder.HitResponse> orig,
        HutongGames.PlayMaker.Actions.ReceivedDamageBase self,
        HitInstance damageInstance
    ) {
        if (self.Fsm.GameObject.TryGetComponent<GeoRock>(out var rock) && GeoRockHold.Rocks.TryGetValue(rock, out var held) &&
            self.CanRespondToHit(damageInstance)) {
            var remote = RemoteAttackComponent.IsRemoteAttack(damageInstance.Source) ||
                         IsRemotePlayerSource(damageInstance.Source);
            var world = BlockedHits.World(IsLocalHitSource(damageInstance), remote, damageInstance.IsHeroDamage);
            if (held.LeavesOut(own: !remote && !world)) {
                Logger.Info($"Geo rock {rock.name}: a hit already paid from its count, left out");
                return IHitResponder.Response.None;
            }
        }

        return orig(self, damageInstance);
    }

    /// <summary>
    /// (coop) Hook for <see cref="HitResponse"/>.<see cref="HitResponse.Hit"/>: a remote player's hit on the local
    /// player's cocoon is ignored, since each game's cocoon is its own player's and both lie at the room's corpse
    /// marker (<see cref="PersonalCocoon"/>). Every other object that answers hits this way still takes them.
    /// </summary>
    private IHitResponder.HitResponse HitResponseOnHit(
        Func<HitResponse, HitInstance, IHitResponder.HitResponse> orig,
        HitResponse self,
        HitInstance damageInstance
    ) {
        if (PersonalCocoon.KeepsRemoteHitsOff() && PersonalCocoon.Is(self.gameObject.name) &&
            RemoteAttackComponent.IsRemoteAttack(damageInstance.Source)) {
            return IHitResponder.Response.None;
        }

        return orig(self, damageInstance);
    }

    /// <summary>A silk grub cocoon's drop item, unset while a remote player's hit runs (<see cref="GrubCocoonHits"/>).</summary>
    private static readonly AccessTools.FieldRef<SilkGrubCocoon, CollectableItem> GrubDropRef =
        AccessTools.FieldRefAccess<SilkGrubCocoon, CollectableItem>("dropItem");

    /// <summary>Whether a remote player's hit on a silk grub cocoon is running here (its silk is not this hero's).</summary>
    private static bool _remoteGrubHit;

    /// <summary>
    /// (coop, 0.3.23 world Task 13) Hook for <see cref="HitRigidbody2D"/>.<see cref="HitRigidbody2D.Hit"/>, which answers
    /// a silk grub cocoon's hits (its OnHit calls <see cref="SilkGrubCocoon.WasHit"/> in the same call): a remote
    /// player's hit still plays here (its sway, effects, and its break), but with the cocoon's drop item unset and
    /// <see cref="HeroController.SilkGain()"/> skipped, so the grub drops and the silk comes only in the hitter's game
    /// (<see cref="GrubCocoonHits"/>). Every other body takes its hits as before.
    /// </summary>
    private IHitResponder.HitResponse HitRigidbody2DOnHit(
        Func<HitRigidbody2D, HitInstance, IHitResponder.HitResponse> orig,
        HitRigidbody2D self,
        HitInstance damageInstance
    ) {
        if (!GrubCocoonHits.KeepsOwn(RemoteAttackComponent.IsRemoteAttack(damageInstance.Source)) ||
            self.GetComponentInParent<SilkGrubCocoon>() is not { } grub) {
            return orig(self, damageInstance);
        }

        var drop = GrubDropRef(grub);
        GrubDropRef(grub) = null!;
        _remoteGrubHit = true;
        try {
            return orig(self, damageInstance);
        } finally {
            _remoteGrubHit = false;
            GrubDropRef(grub) = drop;
        }
    }

    /// <summary>
    /// (coop, 0.3.23 world Task 13) Hook for <see cref="HeroController.SilkGain()"/>: skipped while a remote player's hit
    /// on a silk grub cocoon runs (<see cref="HitRigidbody2DOnHit"/>), since that silk is the hitter's.
    /// </summary>
    private void HeroControllerOnSilkGain(Action<HeroController> orig, HeroController self) {
        if (_remoteGrubHit) {
            return;
        }

        orig(self);
    }

    /// <summary>
    /// Hook for <see cref="NailSlashTerrainThunk"/>.<see cref="NailSlashTerrainThunk.OnCollisionEnter2D"/> to ignore
    /// terrain collisions of remote players' nail slashes. The terrain thunk recoils the local player when a slash
    /// hits a wall with a <see cref="TinkEffect"/>. It also dereferences the <see cref="HeroController"/> of the
    /// player that the slash belongs to, which does not exist for a remote player.
    /// </summary>
    private void NailSlashTerrainThunkOnCollisionEnter2D(
        Action<NailSlashTerrainThunk, Collision2D> orig,
        NailSlashTerrainThunk self,
        Collision2D collision
    ) {
        if (RemoteAttackComponent.IsRemoteAttack(self.gameObject)) {
            return;
        }

        orig(self, collision);
    }
}
