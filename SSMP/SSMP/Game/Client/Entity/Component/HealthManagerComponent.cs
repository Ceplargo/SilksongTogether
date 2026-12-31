using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using MonoMod.RuntimeDetour;
using SSMP.Game.Client.Save;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using TeamCherry.SharedUtils;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

#pragma warning disable CS0414 // Field is assigned but its value is never used

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the <see cref="HealthManager"/> component of the entity.
internal class HealthManagerComponent : EntityComponent {
    private const BindingFlags HookBindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const float ControlledHealCorrectionDelaySeconds = 0.4f;

    /// <summary>
    /// Host-client pair of health manager components of the entity.
    /// </summary>
    private readonly HostClientPair<HealthManager> _healthManager;

    /// <summary>Whether this kind's copy follows its scripted death (SpecialDeath.KindFollows).</summary>
    private readonly bool _followsScriptedDeath;

    /// <summary>
    /// (coop) Each loaded component by its original's and its copy's health manager (instance ids), for GamePatcher's
    /// hit hooks.
    /// </summary>
    private static readonly Dictionary<int, HealthManagerComponent> ByManager = new();

    private readonly int _hostId, _clientId;

    /// <summary>
    /// (coop) The stun this game's own hits gave its copy of the enemy since its last health change was sent: sent with
    /// the next, so the scene host's game plays that landed hit with the stun it had here.
    /// </summary>
    private float _pendingStun;

    /// <summary>(coop) This game's own last hit on the enemy and its frame, sent with the drop it made (HitKind).</summary>
    private int _pendingKind;

    private int _pendingKindFrame = -10;

    /// <summary>
    /// Host death effects used to capture the emitted corpse snapshot.
    /// </summary>
    private readonly EnemyDeathEffects? _hostDeathEffects;

    /// <summary>
    /// Client death effects used to enable local physics on emitted corpses.
    /// </summary>
    private readonly EnemyDeathEffects? _clientDeathEffects;

    /// <summary>
    /// The host corpse emitted by the current death call.
    /// </summary>
    private GameObject? _hostCorpse;

    /// <summary>
    /// The client corpse emitted by the current death call.
    /// </summary>
    private GameObject? _clientCorpse;

    /// <summary>
    /// (coop) Scene host: hands a corpse to the enemy's thrown component, which numbers it and sends where it is until
    /// it is switched off; 0 when it is not followed. Set by the entity.
    /// </summary>
    public System.Func<GameObject, byte>? TrackCorpse { get; set; }

    /// <summary>
    /// (coop) Other games: hands their corpse to the thrown component, to follow the scene host's of that number.
    /// </summary>
    public System.Action<byte, GameObject>? FollowCorpse { get; set; }

    /// <summary>
    /// (coop) Scene host: the enemy's hurt-box poll (DamageHeroComponent.OnUpdate), run as it dies, before the death is
    /// sent (DeathOrder.ShowsLastBox). Set by the entity.
    /// </summary>
    public System.Action? PollBoxes { get; set; }

    /// <summary>
    /// (coop) Whether a corpse of this name follows the scene host's (FollowedCorpses).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsCorpse(string name) => FollowedCorpses.Has(name);

    /// <summary>
    /// Boolean indicating whether the health manager of the client entity is allowed to die.
    /// </summary>
    private bool _allowDeath;

    /// <summary>
    /// MonoMod hook for HealthManager.Die.
    /// </summary>
    private Hook? _healthManagerDieHook;

    /// <summary>
    /// The last value for the "invincible" variable of the health manager.
    /// </summary>
    private bool _lastInvincible;

    /// <summary>
    /// The last synced HP value of the health manager.
    /// </summary>
    private int _lastHp;

    /// <summary>(coop, 0.6) MonoMod hook for BlackThreadState.SetupThreaded, made once (<see cref="SetupHealth"/>).</summary>
    private static Hook? _threadedSetupHook;

    /// <summary>(coop, 0.6 enemies B) MonoMod hooks for BlackThreadState.DoAttack and CancelAttack, made once
    /// (<see cref="ThreadAttack"/>).</summary>
    private static Hook? _threadAttackHook, _threadCancelHook;

    /// <summary>(coop, 0.6 test PC opt-204) The one HealthManager.Die hook of every copy (<see cref="SharedDie"/>).</summary>
    private static Hook? _sharedDieHook;

    /// <summary>(coop, 0.6 enemies B, Task 9) MonoMod hook for BlackThreadState.SetVisiblyThreaded, made once
    /// (<see cref="ThreadAttack.ShowOf"/>).</summary>
    private static Hook? _threadShownHook;

    /// <summary>(coop, 0.6 world A) MonoMod hook for BlackThreadState.OnStart, made once: a copy's destroyed cached
    /// sprites go before its first threaded setup (<see cref="DropDestroyedSprites"/>).</summary>
    private static Hook? _threadStartHook;

    /// <summary>(coop, 0.7.3) See <see cref="OnBlueUpdate"/>.</summary>
    private static Hook? _blueHealHook;

    /// <summary>(coop, 0.7.3) See <see cref="OnCorpseVoice"/>.</summary>
    private static Hook? _corpseVoiceHook;

    /// <summary>(coop, 0.7.3) See <see cref="OnCorpseBreaks"/>.</summary>
    private static Hook? _corpseBreakHook;

    /// <summary>(coop, 0.7.3) See <see cref="OnFlingOnStart"/>.</summary>
    private static Hook? _flingOnStartHook;

    private static readonly FieldInfo? ThreadSpritesField = typeof(BlackThreadState).GetField("tk2dSprites", HookBindingFlags);

    private static readonly FieldInfo? ThreadRenderersField =
        typeof(BlackThreadState).GetField("tk2dSpriteRenderers", HookBindingFlags);

    private static readonly FieldInfo?[] ThreadColorFields = [
        typeof(BlackThreadState).GetField("initialColors", HookBindingFlags),
        typeof(BlackThreadState).GetField("startColors", HookBindingFlags)
    ];

    private static readonly MethodInfo? SetVisiblyThreadedMethod =
        typeof(BlackThreadState).GetMethod("SetVisiblyThreaded", HookBindingFlags);

    private static readonly MethodInfo? SetBlackThreadAmountMethod =
        typeof(BlackThreadState).GetMethod("SetBlackThreadAmount", HookBindingFlags);

    private static readonly FieldInfo?[] OwnThreadWaits = [
        typeof(BlackThreadState).GetField("waitRangeRoutine", HookBindingFlags),
        typeof(BlackThreadState).GetField("becomeThreadedRoutine", HookBindingFlags)
    ];

    private static readonly PropertyInfo? IsInForcedSingProperty =
        typeof(BlackThreadState).GetProperty(nameof(BlackThreadState.IsInForcedSing));

    private static readonly HarmonyLib.AccessTools.FieldRef<BlackThreadState, GameObject> ActiveAttackRef =
        HarmonyLib.AccessTools.FieldRefAccess<BlackThreadState, GameObject>("activeAttack");

    private static readonly HarmonyLib.AccessTools.FieldRef<BlackThreadState, Dictionary<BlackThreadAttack, GameObject>>
        SpawnedAttacksRef =
            HarmonyLib.AccessTools.FieldRefAccess<BlackThreadState, Dictionary<BlackThreadAttack, GameObject>>(
                "spawnedAttackObjs");

    private static readonly PropertyInfo? CentreOffsetProperty =
        typeof(BlackThreadState).GetProperty("CentreOffset", HookBindingFlags);

    /// <summary>(coop, 0.7.1 looks) The enemy's pulse, which writes its sprites' colours each frame, paused through the
    /// copy's attack tint as ThreadAttackTest pauses it (<see cref="TintThread"/>).</summary>
    private static readonly FieldInfo? PulseRoutineField = typeof(BlackThreadState).GetField("pulseRoutine", HookBindingFlags);

    private static readonly MethodInfo? StopPulseMethod = typeof(BlackThreadState).GetMethod("StopPulseRoutine", HookBindingFlags);

    private static readonly MethodInfo? StartPulseMethod = typeof(BlackThreadState).GetMethod("StartPulseRoutine", HookBindingFlags);

    /// <summary>(coop, 0.7.1 looks) The copy's attack tint running (<see cref="TintThread"/>), and whether the scene host
    /// cut the attack since it started.</summary>
    private Coroutine? _tint;

    private bool _tintCut;

    /// <summary>
    /// The last value for the "invincibleFromDirection" variable of the health manager.
    /// </summary>
    private int _lastInvincibleFromDirection;

    /// <summary>
    /// The current scene host epoch from our perspective.
    /// </summary>
    private uint _currentHealthEpoch;

    /// <summary>
    /// The highest received scene host epoch.
    /// </summary>
    private uint _lastReceivedHealthEpoch;

    /// <summary>
    /// Whether a controlled client-side HP increase should be rolled back to the last authoritative value.
    /// </summary>
    private bool _hasPendingControlledHealCorrection;

    /// <summary>
    /// Unscaled time at which the next controlled heal correction should be applied.
    /// </summary>
    private float _pendingControlledHealCorrectionAt;

    public HealthManagerComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        HostClientPair<HealthManager> healthManager,
        bool followsScriptedDeath = false
    ) : base(netClient, entityId, gameObject) {
        _healthManager = healthManager;
        _followsScriptedDeath = followsScriptedDeath;
        _hostId = healthManager.Host.GetInstanceID();
        _clientId = healthManager.Client.GetInstanceID();
        ByManager[_hostId] = this;
        ByManager[_clientId] = this;

        _hostDeathEffects = gameObject.Host.GetComponent<EnemyDeathEffects>();
        if (_hostDeathEffects != null) {
            _hostDeathEffects.CorpseEmitted += OnHostCorpseEmitted;
        }

        _clientDeathEffects = gameObject.Client.GetComponent<EnemyDeathEffects>();
        if (_clientDeathEffects != null) {
            _clientDeathEffects.CorpseEmitted += OnClientCorpseEmitted;
        }

        _lastInvincible = healthManager.Host.IsInvincible;
        _lastHp = healthManager.Host.hp;
        _lastInvincibleFromDirection = healthManager.Host.InvincibleFromDirection;

        // Get the largest overload of Die from HealthManager, because that is the method that is getting called by
        // all other overloads regardless
        var dieMethod = typeof(HealthManager).GetMethod(
            nameof(HealthManager.Die),
            HookBindingFlags,
            Type.DefaultBinder,
            [
                typeof(float?), typeof(AttackTypes), typeof(NailElements), typeof(GameObject),
                typeof(bool), typeof(float), typeof(bool), typeof(bool)
            ],
            null
        );

        if (dieMethod == null) {
            throw new MissingMethodException(
                typeof(HealthManager).FullName,
                $"{nameof(HealthManager.Die)}(float?, {nameof(AttackTypes)}, bool)"
            );
        }

        // (coop, 0.6 test PC opt-204) made once for every copy, not once per copy (SharedDie)
        if (SharedDie.Shares()) {
            _sharedDieHook ??= new Hook(dieMethod, SharedOnDie);
        } else {
            _healthManagerDieHook = new Hook(dieMethod, HealthManagerOnDie);
        }

        if (_threadedSetupHook == null &&
            typeof(BlackThreadState).GetMethod("SetupThreaded", HookBindingFlags) is { } setupThreaded) {
            _threadedSetupHook = new Hook(setupThreaded, OnSetupThreaded);
        }

        if (_threadAttackHook == null &&
            typeof(BlackThreadState).GetMethod("DoAttack", HookBindingFlags) is { } doAttack &&
            typeof(BlackThreadState).GetMethod(nameof(BlackThreadState.CancelAttack), HookBindingFlags) is { } cancel) {
            _threadAttackHook = new Hook(doAttack, OnDoAttack);
            _threadCancelHook = new Hook(cancel, OnCancelAttack);
        }

        if (_threadShownHook == null && SetVisiblyThreadedMethod != null) {
            _threadShownHook = new Hook(SetVisiblyThreadedMethod, OnSetVisiblyThreaded);
        }

        if (_threadStartHook == null &&
            typeof(BlackThreadState).GetMethod(nameof(BlackThreadState.OnStart), HookBindingFlags) is { } onStart) {
            _threadStartHook = new Hook(onStart, OnThreadStart);
        }

        if (_blueHealHook == null && typeof(LifebloodState).GetMethod("Update", HookBindingFlags) is { } blueUpdate) {
            _blueHealHook = new Hook(blueUpdate, OnBlueUpdate);
        }

        if (_corpseVoiceHook == null && typeof(ActiveCorpse).GetMethod("PlayVoice", HookBindingFlags) is { } playVoice) {
            _corpseVoiceHook = new Hook(playVoice, OnCorpseVoice);
        }

        if (_corpseBreakHook == null && typeof(FlingUtils).GetMethod(nameof(FlingUtils.FlingChildren), BindingFlags.Static | BindingFlags.Public) is { } breaks) {
            _corpseBreakHook = new Hook(breaks, OnCorpseBreaks);
        }

        if (_flingOnStartHook == null && typeof(FlingChildrenOnStart).GetMethod("DoFling", HookBindingFlags) is { } fling) {
            _flingOnStartHook = new Hook(fling, OnFlingOnStart);
        }

        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdate;
    }

    /// <summary>
    /// (coop, 0.6) A health change the game's own threaded setup makes is the entity's start health in this game, not a
    /// change to send or, in a copy's game, a heal to put back (<see cref="SetupHealth"/>).
    /// </summary>
    private static void OnSetupThreaded(Action<BlackThreadState, bool> orig, BlackThreadState self, bool isFirst) {
        var manager = self.GetComponent<HealthManager>();
        var before = manager != null ? manager.hp : 0;
        orig(self, isFirst);
        if (manager == null || !ByManager.TryGetValue(manager.GetInstanceID(), out var c)) return;
        if (manager.hp != before && SetupHealth.KeepsHost(c._hostHealthSeen)) {
            if (LogsHealth) {
                Logger.Debug($"(coop) threaded setup put back on a health from another game: {manager.name} " +
                             $"{manager.hp} to {before}");
            }

            manager.hp = before;
            return;
        }

        var active = manager == (c.IsControlled ? c._healthManager.Client : c._healthManager.Host);
        var start = SetupHealth.Start(c._lastHp, before, manager.hp, active);
        if (start == c._lastHp) return;
        if (LogsHealth) {
            Logger.Debug($"(coop) threaded setup's health taken: {manager.name} {before} to {manager.hp}, last " +
                         $"{c._lastHp} to {start}, controlled {c.IsControlled}");
        }

        c._lastHp = start;
        c._hasPendingControlledHealCorrection = false;
    }

    /// <summary>(coop, 0.6 enemies B) The scene host's enemy began its Black Thread attack: its copies play it, facing
    /// as it did (<see cref="ThreadAttack"/>).</summary>
    private static void OnDoAttack(Action<BlackThreadState, BlackThreadAttack> orig, BlackThreadState self,
        BlackThreadAttack attack) {
        orig(self, attack);
        var active = ActiveAttackRef(self);
        if (attack == null || active == null || !ThreadAttack.CopiesThreadAttack()) return;
        SendThreadAttack(self, attack.name, active.transform.localScale.x, active.transform.localEulerAngles.z);
    }

    /// <summary>(coop, 0.6 enemies B) The scene host's enemy's Black Thread attack was cut short (a stun, its death):
    /// its copies' too.</summary>
    private static void OnCancelAttack(Action<BlackThreadState> orig, BlackThreadState self) {
        var was = ActiveAttackRef(self) != null;
        orig(self);
        if (was && ThreadAttack.CopiesThreadAttack()) SendThreadAttack(self, null, 0f, 0f);
    }

    /// <summary>(coop, 0.6 enemies B, Task 9) The scene host's enemy turned visibly threaded (its own range and sing
    /// wait ended, or a hit): its copies turn so too (<see cref="ShowThreaded"/>).</summary>
    private static void OnSetVisiblyThreaded(Action<BlackThreadState> orig, BlackThreadState self) {
        orig(self);
        if (!ThreadAttack.ShowsThreaded()) return;
        var manager = self.GetComponent<HealthManager>();
        if (manager == null || !ByManager.TryGetValue(manager.GetInstanceID(), out var c) ||
            c._hostId != manager.GetInstanceID() || c.IsControlled) return;
        var data = ObjectPool<EntityNetworkData>.Get();
        data.Type = EntityComponentType.BlackThreadShown;
        data.Packet.Write(true);
        c.SendData(data);
        if (LogsHealth) Logger.Debug($"(coop) thread shown sent: {manager.name}, frame {Time.frameCount}");
    }

    /// <summary>
    /// (coop, 0.6 enemies B, Task 9) The copy turns visibly threaded as the scene host's enemy did. Its own wait (this
    /// game's hero in range, then a sing its FSM, which follows the host's, never reached: NOTES 1095) is stopped, as
    /// it would end in the copy's own attack routine; the scene host's attacks come by <see cref="PlayThreadAttack"/>.
    /// Then the game's own SetVisiblyThreaded (the pulse, the void damage, the voice, and what its death and hits
    /// spawn), and the look BecomeThreadedRoutine gives it: the start effect, 0.4 s, the black over 0.3 s.
    /// </summary>
    private void ShowThreaded(bool late) {
        var copy = _healthManager.Client;
        var state = copy != null ? copy.GetComponent<BlackThreadState>() : null;
        if (state == null || SetVisiblyThreadedMethod == null) return;
        DropDestroyedSprites(state);  // a late entry can come before the copy's Start
        var how = ThreadAttack.ShowOf(state.IsVisiblyThreaded, late);
        if (how == ThreadAttack.Shown.None) return;
        foreach (var wait in OwnThreadWaits) {
            if (wait?.GetValue(state) is Coroutine running) state.StopCoroutine(running);
            wait?.SetValue(state, null);
        }

        IsInForcedSingProperty?.SetValue(state, false);
        SetVisiblyThreadedMethod.Invoke(state, null);
        if (LogsHealth) Logger.Debug($"(coop) thread shown: {copy!.name} {how}, frame {Time.frameCount}");
        if (how == ThreadAttack.Shown.AtOnce) {
            SetBlackThreadAmountMethod?.Invoke(state, [1f]);
            return;
        }

        var start = global::GlobalSettings.Effects.BlackThreadEnemyStartEffect;
        var centre = CentreOffsetProperty?.GetValue(state) is Vector2 offset ? offset : Vector2.zero;
        if (start != null) start.Spawn(state.transform, centre);
        state.StartCoroutine(FadeInThread(state));
    }

    /// <summary>(coop, 0.6 world A) Before BlackThreadState's first setup (its Start): a copy's destroyed cached sprites
    /// go (<see cref="DropDestroyedSprites"/>).</summary>
    private static bool OnThreadStart(Func<BlackThreadState, bool> orig, BlackThreadState self) {
        DropDestroyedSprites(self);
        return orig(self);
    }

    /// <summary>(coop, 0.6 world A) The sprites a copy's BlackThreadState cached in its Awake that SSMP destroyed since
    /// (the original's copied corpse) go from its four index-aligned arrays together (<see cref="ThreadSprites"/>); an
    /// original's, with none destroyed, stay as they are.</summary>
    private static void DropDestroyedSprites(BlackThreadState state) {
        if (!ThreadSprites.DropsDestroyedSprites() || ThreadSpritesField?.GetValue(state) is not tk2dSprite[] sprites) return;
        var renderers = ThreadRenderersField?.GetValue(state) as MeshRenderer[];
        var alive = new bool[sprites.Length];
        for (var i = 0; i < sprites.Length; i++) {
            alive[i] = sprites[i] && (renderers == null || i >= renderers.Length || renderers[i]);
        }

        if (ThreadSprites.Kept(alive) is not { } kept) return;
        ThreadSpritesField.SetValue(state, ThreadSprites.Pick(sprites, kept));
        if (renderers is { Length: var n } && n == sprites.Length) {
            ThreadRenderersField!.SetValue(state, ThreadSprites.Pick(renderers, kept));
        }

        foreach (var field in ThreadColorFields) {
            if (field?.GetValue(state) is Color[] colors && colors.Length == sprites.Length) {
                field.SetValue(state, ThreadSprites.Pick(colors, kept));
            }
        }

        if (LogsHealth) Logger.Debug($"(coop) destroyed thread sprites dropped: {state.name} {sprites.Length} to {kept.Length}");
    }

    /// <summary>BlackThreadState.BecomeThreadedRoutine's look, without its sing wait or its attack routine.</summary>
    private static System.Collections.IEnumerator FadeInThread(BlackThreadState state) {
        yield return new WaitForSeconds(0.4f);
        for (var elapsed = 0f; elapsed < 0.3f; elapsed += Time.deltaTime) {
            SetBlackThreadAmountMethod?.Invoke(state, [elapsed / 0.3f]);
            yield return null;
        }

        SetBlackThreadAmountMethod?.Invoke(state, [1f]);
    }

    /// <summary>(coop, 0.6 enemies B) Sends a Black Thread attack's start (its name, its x scale, its angle) or its cut,
    /// from the scene host's game only.</summary>
    private static void SendThreadAttack(BlackThreadState state, string? attack, float scaleX, float angle) {
        var manager = state.GetComponent<HealthManager>();
        if (manager == null || !ByManager.TryGetValue(manager.GetInstanceID(), out var c) ||
            c._hostId != manager.GetInstanceID() || c.IsControlled) return;
        var data = ObjectPool<EntityNetworkData>.Get();
        data.Type = EntityComponentType.BlackThreadAttack;
        data.Packet.Write(attack != null);
        if (attack != null) {
            data.Packet.Write(attack);
            data.Packet.Write(scaleX);
            data.Packet.Write(angle);
        }

        c.SendData(data);
        if (LogsHealth) {
            Logger.Debug($"(coop) thread attack sent: {manager.name} {attack ?? "cut"}, scale x {scaleX}, angle " +
                         $"{angle}, frame {Time.frameCount}");
        }
    }

    /// <summary>
    /// (coop, 0.6 enemies B) The scene host's Black Thread attack, played by the copy as BlackThreadState.DoAttack does,
    /// facing as the host's did: the copy's own DoAttack would face its own game's hero.
    /// shortcut: the copy's activeAttack stays set after the attack ends on its own (the host's coroutine clears it
    /// with no call to hook), so its recoil stays 0.2 until the next attack or cut; send the end if that shows.
    /// </summary>
    private void PlayThreadAttack(bool attack, string name, float scaleX, float angle) {
        var copy = _healthManager.Client;
        var state = copy != null ? copy.GetComponent<BlackThreadState>() : null;
        if (state == null) return;
        if (!attack) {
            state.CancelAttack();
            _tintCut = true;
            return;
        }

        var spawned = SpawnedAttacksRef(state);
        var keys = new List<BlackThreadAttack>(spawned.Keys);
        var i = ThreadAttack.Pick(keys.ConvertAll(k => k != null ? k.name : ""), name);
        if (i < 0 || !spawned.TryGetValue(keys[i], out var child) || child == null) {
            Logger.Warn($"(coop) thread attack {name} not on {copy!.name}'s copy ({keys.Count} attacks)");
            return;
        }

        child.SetActive(false);
        ActiveAttackRef(state) = child;
        var t = child.transform;
        if (CentreOffsetProperty?.GetValue(state) is Vector2 centre) t.localPosition = centre;
        var scale = keys[i].Prefab.transform.localScale;
        scale.x = ThreadAttack.Facing(scaleX, scale.x);
        t.localScale = scale;
        if (keys[i].CounterRotate) {
            var turn = t.localEulerAngles;
            turn.z = angle;
            t.localEulerAngles = turn;
        }

        child.SetActive(true);
        if (ThreadTint.Follows()) {
            if (_tint != null) state.StopCoroutine(_tint);
            _tint = state.StartCoroutine(TintThread(state, keys[i].Duration));
        }

        if (LogsHealth) {
            Logger.Debug($"(coop) thread attack played: {copy!.name} {name}, scale x {scale.x}, frame {Time.frameCount}");
        }
    }

    /// <summary>
    /// (coop, 0.7.1 looks; known-differences row 63) The tint ThreadAttackTest gives the scene host's enemy through its
    /// attack, on the copy: black as the attack comes (the host's fade to black came before its word), held for the
    /// attack's Duration or until the host's cut, then back to its own colours by the game's curve, its pulse paused
    /// meanwhile (<see cref="ThreadTint"/>).
    /// </summary>
    private System.Collections.IEnumerator TintThread(BlackThreadState state, float hold) {
        if (ThreadSpritesField?.GetValue(state) is not tk2dSprite[] sprites ||
            ThreadColorFields[0]?.GetValue(state) is not Color[] initial || initial.Length != sprites.Length) {
            _tint = null;
            yield break;
        }

        var pulsing = PulseRoutineField?.GetValue(state) != null;
        StopPulseMethod?.Invoke(state, null);
        var fade = global::GlobalSettings.Effects.BlackThreadEnemyAttackTintDuration;
        var curve = global::GlobalSettings.Effects.BlackThreadEnemyAttackTintCurve;
        _tintCut = false;
        for (var since = 0f; ; since += Time.deltaTime) {
            if (_tintCut) {
                hold = Mathf.Min(hold, since);
                _tintCut = false;
            }

            if (ThreadTint.Back(since, hold, fade) is not { } back) break;
            var t = curve != null ? curve.Evaluate(back) : back;
            for (var k = 0; k < sprites.Length; k++) {
                if (sprites[k]) sprites[k].color = Color.Lerp(Color.black, initial[k], t);
            }

            yield return null;
        }

        for (var k = 0; k < sprites.Length; k++) {
            if (sprites[k]) sprites[k].color = initial[k];
        }

        if (pulsing) StartPulseMethod?.Invoke(state, null);
        _tint = null;
    }

    /// <summary>
    /// Captures the corpse emitted by the host death lifecycle.
    /// </summary>
    private void OnHostCorpseEmitted(GameObject corpse) {
        _hostCorpse = corpse;
        KeepAnimating(corpse);
    }

    /// <summary>
    /// Enables local physics for a remote corpse and all of its body parts.
    /// </summary>
    private void OnClientCorpseEmitted(GameObject corpse) {
        if (corpse == null) {
            return;
        }

        _clientCorpse = corpse;
        RestoreCorpsePhysics(corpse);
        KeepAnimating(corpse);
    }

    /// <summary>
    /// (coop, 0.7 hits Task 7b, E4) A corpse that always animates (CorpseAnimators): its Animators stop culling, in the
    /// scene host's game and the others, so its blast goes off and ends on camera or not. The game makes each
    /// enemy's corpse once (its death effects' child), so the mode stays with it.
    /// </summary>
    private static void KeepAnimating(GameObject? corpse) {
        if (corpse == null || !CorpseAnimators.Runs(corpse.name)) {
            return;
        }

        foreach (var animator in corpse.GetComponentsInChildren<Animator>(true)) {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    /// <summary>
    /// Restores simulation for a corpse and all of its body parts on the local client, each with the body type it has
    /// in the scene host's game: the one it had before SSMP made the copy's bodies kinematic, else the one the game's
    /// death gave it. Making every body dynamic let gravity and explosions push off a corpse its own FSM moves as a
    /// kinematic body (the Last Judge's, 4 to 11 units, so her explosions went off elsewhere).
    /// </summary>
    /// <param name="corpse">The emitted corpse to make physics-driven.</param>
    private static void RestoreCorpsePhysics(GameObject corpse) {
        if (corpse == null) {
            return;
        }

        foreach (var rigidbody in corpse.GetComponentsInChildren<Rigidbody2D>(true)) {
            if (rigidbody == null) {
                continue;
            }

            rigidbody.simulated = true;
            rigidbody.bodyType = CorpseBodyType(EntityInitializer.OriginalBodyType(rigidbody) ?? rigidbody.bodyType);
        }
    }

    /// <summary>
    /// The body type a remote corpse's rigidbody gets: its own. Not inlined: the death_places check's twin skips it,
    /// which gives the default, Dynamic, as before this fix.
    /// </summary>
    /// <param name="own">The body type the corpse's rigidbody has in the scene host's game.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static RigidbodyType2D CorpseBodyType(RigidbodyType2D own) => own;

    /// <summary>
    /// Applies the host corpse's initial transform and velocity to the local corpse.
    /// </summary>
    /// <param name="corpse">The local corpse receiving the snapshot.</param>
    /// <param name="position">The host corpse's world position.</param>
    /// <param name="rotation">The host corpse's world rotation around the z-axis.</param>
    /// <param name="velocity">The host corpse's initial linear velocity.</param>
    internal static void ApplyCorpseSnapshot(
        GameObject corpse,
        Vector2 position,
        float rotation,
        Vector2 velocity
    ) {
        if (corpse == null) {
            return;
        }

        var transform = corpse.transform;
        transform.position = new Vector3(position.x, position.y, transform.position.z);
        transform.rotation = Quaternion.Euler(0f, 0f, rotation);

        var rigidbody = corpse.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return;
        }

        rigidbody.position = position;
        rigidbody.rotation = rotation;
        rigidbody.linearVelocity = velocity;
    }

    /// <summary>
    /// (coop, 0.6 enemies B, Task 8) The scene host's game: the corpse this enemy's last EmitCorpse made outside a death
    /// (a SimulateDeath, which sends it with its action), taken so it is sent once; null for a copy, or when none was
    /// made since.
    /// </summary>
    internal static GameObject? TakeHostCorpse(GameObject enemy, out byte number) {
        number = 0;
        var manager = enemy.GetComponent<HealthManager>();
        if (manager == null || !ByManager.TryGetValue(manager.GetInstanceID(), out var c) ||
            c._hostId != manager.GetInstanceID() || c.IsControlled) {
            return null;
        }

        var corpse = c._hostCorpse;
        c._hostCorpse = null;
        if (corpse == null) {
            return null;
        }

        number = c.NumberCorpse(corpse);
        return corpse;
    }

    /// <summary>The scene host's game: the thrown component's number for a corpse that is followed, else 0.</summary>
    private byte NumberCorpse(GameObject corpse) =>
        FollowsCorpse(corpse.name) || Piece(corpse) != null ? TrackCorpse?.Invoke(Piece(corpse) ?? corpse) ?? 0 : (byte) 0;

    /// <summary>(coop, 0.7.3) The piece of a corpse that follows the scene host's (FollowedCorpses.PieceOf), or null. Asked
    /// as it dies: a new corpse throws its parts a frame later. One the pool gives again throws them as it is spawned, so its
    /// piece has left already: it is among the parts thrown last (OnCorpseBreaks).</summary>
    private static GameObject? Piece(GameObject corpse) {
        if (FollowedCorpses.PieceOf(corpse.name) is not { } path) return null;
        var piece = corpse.transform.Find(path);
        if (piece == null && _thrown.Parts != null && _thrown.Frame == Time.frameCount) {
            piece = _thrown.Parts.transform.Find(FollowedCorpses.InParts(path));
        }

        return piece != null ? piece.gameObject : null;
    }

    /// <summary>(coop, 0.7.3) The holder of the parts a corpse threw last, and the frame of it.</summary>
    private static (GameObject? Parts, int Frame) _thrown;

    /// <summary>
    /// (0.7.2) The other games: a copied SimulateDeath's corpse follows the scene host's of that number, as a death's
    /// does; 0 is not followed.
    /// </summary>
    internal static void FollowHostCorpse(GameObject enemy, byte number, GameObject corpse) {
        var manager = enemy.GetComponent<HealthManager>();
        if (number != 0 && manager != null && ByManager.TryGetValue(manager.GetInstanceID(), out var c)) {
            c.FollowCorpse?.Invoke(number, Piece(corpse) ?? corpse);
        }
    }

    /// <summary>
    /// (coop, 0.6 test PC opt-204) The shared Die hook: the component that owns the health manager (its original's or
    /// its copy's) handles it, as its own hook did; a health manager no copy owns runs the game's own Die.
    /// </summary>
    private static void SharedOnDie(
        Action<HealthManager, float?, AttackTypes, NailElements, GameObject, bool, float, bool, bool> orig,
        HealthManager self,
        float? attackDirection,
        AttackTypes attackType,
        NailElements nailElements,
        GameObject gameObject,
        bool ignoreEvasion,
        float corpseFlingMultiplier,
        bool overrideSpecialDeath,
        bool disallowDropFlying
    ) {
        var owner = SharedDie.Owner(ByManager, self.GetInstanceID());
        if (owner == null) {
            orig(self, attackDirection, attackType, nailElements, gameObject, ignoreEvasion, corpseFlingMultiplier,
                overrideSpecialDeath, disallowDropFlying);
            return;
        }

        owner.HealthManagerOnDie(orig, self, attackDirection, attackType, nailElements, gameObject, ignoreEvasion,
            corpseFlingMultiplier, overrideSpecialDeath, disallowDropFlying);
    }

    /// <summary>
    /// Callback method for when the health manager dies.
    /// </summary>
    private void HealthManagerOnDie(
        Action<HealthManager, float?, AttackTypes, NailElements, GameObject, bool, float, bool, bool> orig,
        HealthManager self,
        float? attackDirection,
        AttackTypes attackType,
        NailElements nailElements,
        GameObject gameObject,
        bool ignoreEvasion,
        float corpseFlingMultiplier,
        bool overrideSpecialDeath,
        bool disallowDropFlying
    ) {
        if (self != _healthManager.Host && self != _healthManager.Client) {
            InvokeOrig();
            return;
        }

        if (self == _healthManager.Client) {
            if (!_allowDeath) {
                Logger.Info("HealthManager Die was called on client entity");
            } else {
                Logger.Info("HealthManager Die was called on client entity, but it is allowed death");

                InvokeOrig();

                _allowDeath = false;
            }

            return;
        }

        Logger.Info("HealthManager Die was called on host entity");

        // (coop) a hurt box that came on since this frame's poll goes out before the death, so the other games show it:
        // Bone_16's Spike Collider killed a Bone Crawler the frame after its Spike Hit 3 came on, before the poll had sent
        // it, and the friend's copy never showed that box
        if (DeathOrder.ShowsLastBox()) PollBoxes?.Invoke();

        // (coop) the killing hit's health change goes before the death, so the other games play that hit on their copy
        // before it dies (UpdateHealth's PlayMissedHits): sent next frame, it reached a copy already dead, and the
        // friend's game had no hit of the host's kills (Bone_16's Bone Circler in the lava, NOTES 368)
        if (PlaysKillHits()) {
            SendHealth(self);
        }

        _hostCorpse = null;
        var left = self.queuedDropItem;  // (0.7.4) before the death gives it out (QueueToolDrop)
        // (coop, 0.7.4) this death's number, for every game that counts it as a kill
        var death = JournalKills.NewDeath();
        JournalKills.During(self.gameObject, death, InvokeOrig);

        var data = ObjectPool<EntityNetworkData>.Get();
        data.Type = EntityComponentType.Death;

        if (attackDirection.HasValue) {
            data.Packet.Write(true);
            data.Packet.Write(attackDirection.Value);
        } else {
            data.Packet.Write(false);
        }

        data.Packet.Write((byte) attackType);

        data.Packet.Write(ignoreEvasion);

        data.Packet.Write(_hostCorpse != null);
        if (_hostCorpse != null) {
            var corpsePosition = _hostCorpse.transform.position;
            var corpseRigidbody = _hostCorpse.GetComponent<Rigidbody2D>();

            data.Packet.Write(corpsePosition.x);
            data.Packet.Write(corpsePosition.y);
            data.Packet.Write(_hostCorpse.transform.eulerAngles.z);
            data.Packet.Write(corpseRigidbody?.linearVelocity.x ?? 0f);
            data.Packet.Write(corpseRigidbody?.linearVelocity.y ?? 0f);
            ShareCries(_hostCorpse, corpsePosition, corpseRigidbody?.linearVelocity ?? Vector2.zero);
            // (coop) the thrown component's number for it, 0 when it is not followed
            data.Packet.Write(NumberCorpse(_hostCorpse));
        }

        // A scripted death can mark it dead while its native animation still runs.
        data.Packet.Write(SpecialDeath.UsesRegularPath(self.isDead, self.hasSpecialDeath, overrideSpecialDeath,
            _followsScriptedDeath));
        data.Packet.Write(death);
        data.Packet.Write((byte) (left.isQueued && left.dropItem ? left.dropItem.fromDamageType : ToolDamageFlags.None));

        _hostCorpse = null;

        SendData(data);
        return;

        // Utility method to invoke the original method with all the original arguments
        void InvokeOrig() {
            orig(
                self, attackDirection, attackType, nailElements, gameObject, ignoreEvasion, corpseFlingMultiplier,
                overrideSpecialDeath, disallowDropFlying
            );
        }
    }

    /// <summary>
    /// Callback method for updates to check whether health or invincibility changes.
    /// </summary>
    /// <inheritdoc />
    public override void OnUpdate() {
        var observedHealthManager = IsControlled ? _healthManager.Client : _healthManager.Host;
        if (observedHealthManager == null) {
            return;
        }

        // (coop, 0.7.3) the same drops as BattleWave.WaveStarted emptied on the original (WaveDrops)
        if (_healthManager.Client is { } copy && copy && _healthManager.Host is { } original && original &&
            WaveDrops.Empties(original.HasClearedItemDrops, copy.HasClearedItemDrops)) {
            copy.SetGeoSmall(0);
            copy.SetGeoMedium(0);
            copy.SetGeoLarge(0);
            copy.SetShellShards(0);
            copy.ClearItemDropsBattleScene();
        }

        // (coop) another player's landed hits, here in every game: the scene host's of the others (B), and in the
        // others the scene host's and theirs (B's mirror)
        PlayMissedHits(observedHealthManager);

        if (!SendHealth(observedHealthManager)) {
            return;
        }

        var newInvincible = _healthManager.Host.IsInvincible;
        var newInvincibleFromDir = _healthManager.Host.InvincibleFromDirection;

        // Only retrieve and populate invincibilityData from the pool if a value has actually changed,
        // preventing unnecessary allocations on 99.9% of frames.
        if (newInvincible != _lastInvincible || newInvincibleFromDir != _lastInvincibleFromDirection) {
            _lastInvincible = newInvincible;
            _lastInvincibleFromDirection = newInvincibleFromDir;

            var invincibilityData = ObjectPool<EntityNetworkData>.Get();
            invincibilityData.Type = EntityComponentType.Invincibility;

            invincibilityData.Packet.Write(newInvincible);
            invincibilityData.Packet.Write((byte) newInvincibleFromDir);

            SendData(invincibilityData);
        }
    }

    /// <summary>
    /// Sends the health change since the last sent, if any. False while a controlled copy's rise waits for its
    /// correction: nothing else is sent that frame.
    /// </summary>
    private bool SendHealth(HealthManager observedHealthManager) {
        var newHp = observedHealthManager.hp;
        if (newHp != _lastHp) {
            if (IsControlled && newHp > _lastHp) {
                if (_hasPendingControlledHealCorrection) {
                    if (Time.unscaledTime >= _pendingControlledHealCorrectionAt) {
                        _hasPendingControlledHealCorrection = false;
                        if (LogsHealth) {  // (0.6, print only) Bone_18's threaded Pilgrims: 80 in the host's game, 20 here
                            Logger.Debug($"(coop) controlled rise put back: {observedHealthManager.name} {newHp} to " +
                                         $"{_lastHp}, frame {Time.frameCount}");
                        }

                        ApplyHp(_lastHp, triggerHostDeath: false);
                    }
                } else {
                    _hasPendingControlledHealCorrection = true;
                    _pendingControlledHealCorrectionAt = Time.unscaledTime + ControlledHealCorrectionDelaySeconds;
                }

                return false;
            }

            _hasPendingControlledHealCorrection = false;
            var previousHp = _lastHp;
            _lastHp = newHp;
            if (IsControlled) TakeOwnDrop(newHp);

            // Obtain a pooled network data instance to avoid new allocations
            var hpData = ObjectPool<EntityNetworkData>.Get();
            hpData.Type = EntityComponentType.Health;

            hpData.Packet.Write(previousHp);
            hpData.Packet.Write(newHp);
            hpData.Packet.Write(_currentHealthEpoch);
            hpData.Packet.Write(_pendingStun);
            var sentKind = newHp < previousHp ? HitKind.ForDrop(_pendingKind, _pendingKindFrame, Time.frameCount) : HitKind.None;
            hpData.Packet.Write(sentKind);

            SendData(hpData);
            if (LogsHealth) {
                Logger.Debug($"(coop) health sent: {observedHealthManager.name} {previousHp} to {newHp}, controlled {IsControlled}, " +
                             $"stun {_pendingStun}, kind {sentKind}");
            }

            _pendingStun = 0f;
            _pendingKind = HitKind.None;
        }

        return true;
    }

    /// <summary>
    /// (coop, 0.7 sounds A) Whether a hit here or in another follower's game took the copy to 0 or less and the runner's
    /// death for it has not come (<see cref="TakeoverHealth.Dies"/>).
    /// </summary>
    private bool _killPending;

    /// <summary>
    /// (coop, 0.7 sounds A) A controlled copy's own drop, as it is sent: the hidden original takes it too
    /// (<see cref="TakeoverHealth"/>), and its game's own late threaded setup leaves that health alone (KeepsHost).
    /// </summary>
    private void TakeOwnDrop(int newHp) {
        _killPending = newHp <= 0;
        var original = _healthManager.Host;
        if (original == null) return;
        original.hp = TakeoverHealth.OriginalAfter(original.hp, newHp);
        _hostHealthSeen |= original.hp == newHp;
    }

    /// <inheritdoc />
    public override void InitializeHost(uint sceneHostEpoch) {
        ResetHealthOrderingForEpoch(sceneHostEpoch, "InitializeHost");
        var currentHp = GetCurrentHp();
        ApplyHp(currentHp, triggerHostDeath: false);

        var original = _healthManager.Host;
        // (coop, 0.7.1 hits) this game's own poison on its copy goes on ticking on the original it takes over
        if (original != null && _healthManager.Client != null && MovesTicks()) MoveTicks(_healthManager.Client, original);
        var dies = original != null && TakeoverHealth.Dies(_killPending, original.hp, original.isDead,
            original.gameObject.activeInHierarchy);
        _killPending = false;
        if (!dies) return;
        if (LogsHealth) Logger.Debug($"(coop) killed before the takeover, dies at it: {original!.name} {original.hp}");
        original!.Die(null, AttackTypes.Generic, true);
    }

    /// <inheritdoc />
    public override void InitializeClient(uint sceneHostEpoch) {
        ResetHealthOrderingForEpoch(sceneHostEpoch, "InitializeClient");
        var currentHp = GetCurrentHp();
        ApplyHp(currentHp, triggerHostDeath: false);
    }

    /// <summary>
    /// Resets health epoch tracking for a new scene-host epoch.
    /// </summary>
    /// <param name="sceneHostEpoch">The new scene-host epoch assigned by the server.</param>
    private void ResetHealthOrderingForEpoch(uint sceneHostEpoch, string by) {
        if (LogsHealth) {
            Logger.Debug($"(coop) health epoch set: {EpochName()} by {by}, {_currentHealthEpoch}/{_lastReceivedHealthEpoch} " +
                         $"to {sceneHostEpoch}, controlled {IsControlled}, frame {UnityEngine.Time.frameCount}");
        }

        _currentHealthEpoch = sceneHostEpoch;
        _lastReceivedHealthEpoch = sceneHostEpoch;
    }

    /// <summary>(print only, Hang_04's lost friend hits) the enemy the epoch lines name.</summary>
    private string EpochName() => _healthManager.Host != null ? _healthManager.Host.name
        : _healthManager.Client != null ? _healthManager.Client.name : "?";

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        Logger.Info("Received health manager update");

        // (0.3.22) a player's block comes from the hitter's game, which may be a copy's (BlockedHits.SendsPlayer)
        if (!IsControlled && data.Type != EntityComponentType.Health && data.Type != EntityComponentType.BlockedHit) {
            Logger.Info("  Entity was not controlled");
            return;
        }

        switch (data.Type) {
            case EntityComponentType.Death: {
                var attackDirection = new float?();
                if (data.Packet.ReadBool()) {
                    attackDirection = data.Packet.ReadFloat();
                }

                var attackType = (AttackTypes) data.Packet.ReadByte();
                var ignoreEvasion = data.Packet.ReadBool();

                var hasCorpseSnapshot = data.Packet.ReadBool();
                var corpsePosition = Vector2.zero;
                var corpseRotation = 0f;
                var corpseVelocity = Vector2.zero;
                byte corpseNumber = 0;

                if (hasCorpseSnapshot) {
                    corpsePosition = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
                    corpseRotation = data.Packet.ReadFloat();
                    corpseVelocity = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
                    corpseNumber = data.Packet.ReadByte();
                }

                var regularDeath = data.Packet.ReadBool();
                var death = data.Packet.ReadUInt();
                var tool = data.Packet.ReadByte();

                // (coop, 0.7.4) a body the host's game kills again after its death (NOTES 4155): the copy is gone
                if (_healthManager.Client == null) {
                    break;
                }

                // Set a boolean to indicate that the client health manager is allowed to execute the Die method
                _allowDeath = true;
                _killPending = false;
                _clientCorpse = null;
                // The copy dies when the scene host's enemy died and only takes the hit when that did, whatever its own
                // special death says: a summon its boss kills past its special death (the Beastfly's spitters), a copy
                // that missed the SetSpecialDeath of a fight already on (it joined late, or a packet was lost)
                var client = _healthManager.Client;
                var special = client.hasSpecialDeath;
                client.hasSpecialDeath = !regularDeath;
                QueueToolDrop(client, tool);
                // (coop) its death leaves out the hit sounds this game's own killing hit just played (KillSounds)
                if (SkipsKillRepeats()) KillSounds.Seen.BeginDeath(client.GetInstanceID(), Time.unscaledTimeAsDouble);
                try {
                    JournalKills.During(client.gameObject, death, () => client.Die(attackDirection, attackType, ignoreEvasion));
                } finally {
                    KillSounds.Seen.EndDeath();
                }
                if (!client.isDead) client.hasSpecialDeath = special;

                if (hasCorpseSnapshot && _clientCorpse != null) {
                    ApplyCorpseSnapshot(_clientCorpse, corpsePosition, corpseRotation, corpseVelocity);
                    ShareCries(_clientCorpse, corpsePosition, corpseVelocity);
                    if (corpseNumber != 0) {
                        FollowCorpse?.Invoke(corpseNumber, Piece(_clientCorpse) ?? _clientCorpse);
                        // (coop, 0.3.23) its fuse goes off with the scene host's corpse (CorpseFuse)
                        CorpseFuse.Start(_clientCorpse);
                    }
                }

                break;
            }
            case EntityComponentType.Health:
                UpdateHealth(data, alreadyInSceneUpdate);
                break;
            case EntityComponentType.Invincibility: {
                var newInvincible = data.Packet.ReadBool();
                var newInvincibleFromDir = data.Packet.ReadByte();

                if (_healthManager.Host != null) {
                    _healthManager.Host.IsInvincible = newInvincible;
                    _healthManager.Host.InvincibleFromDirection = newInvincibleFromDir;
                }

                if (_healthManager.Client == null) {
                    return;
                }

                _healthManager.Client.IsInvincible = newInvincible;
                _healthManager.Client.InvincibleFromDirection = newInvincibleFromDir;
                break;
            }
            case EntityComponentType.BlockedHit: {
                var x = data.Packet.ReadFloat();
                var y = data.Packet.ReadFloat();
                var angle = data.Packet.ReadFloat();
                // a late entry's catch-up holds the last one, long played
                if (!alreadyInSceneUpdate) PlayBlock(x, y, angle);
                break;
            }
            case EntityComponentType.BlackThreadAttack: {
                var attack = data.Packet.ReadBool();
                var name = attack ? data.Packet.ReadString() : "";
                var scaleX = attack ? data.Packet.ReadFloat() : 0f;
                var angle = attack ? data.Packet.ReadFloat() : 0f;
                // a late entry's catch-up holds the last one, long played
                if (!alreadyInSceneUpdate && ThreadAttack.CopiesThreadAttack()) PlayThreadAttack(attack, name, scaleX, angle);
                break;
            }
            case EntityComponentType.BlackThreadShown: {
                data.Packet.ReadBool();
                // a late entry's catch-up holds it too: the copy turns at once, with no start effect
                if (ThreadAttack.ShowsThreaded()) ShowThreaded(alreadyInSceneUpdate);
                break;
            }
        }
    }

    /// <summary>(coop) HealthManager's own block feedback, which a copy plays for the scene host's block (PlayBlock).</summary>
    private static readonly FieldInfo? BlockHitPrefab = typeof(HealthManager).GetField("blockHitPrefab", HookBindingFlags);

    private static readonly FieldInfo? HasAlternateInvincibleSound =
        typeof(HealthManager).GetField("hasAlternateInvincibleSound", HookBindingFlags);

    private static readonly FieldInfo? AlternateInvincibleSound =
        typeof(HealthManager).GetField("alternateInvincibleSound", HookBindingFlags);

    private static readonly FieldInfo? RegularInvincibleAudio =
        typeof(HealthManager).GetField("regularInvincibleAudio", HookBindingFlags);

    private static readonly FieldInfo? AudioPlayerPrefab = typeof(HealthManager).GetField("audioPlayerPrefab", HookBindingFlags);

    /// <summary>
    /// (coop) This game's enemy (the copy, or the scene host's own for a player's sent block: 0.3.22) shows another
    /// game's block as the game shows its own
    /// (HealthManager.Invincible): its block flash where the sender's went, turned the same, and its invincible
    /// sound; then its tinkTimer is set, as the game sets it (BlockedHits). Not the game's camera shake.
    /// </summary>
    private void PlayBlock(float x, float y, float angle) {
        var copy = IsControlled ? _healthManager.Client : _healthManager.Host;
        if (copy == null || copy.isDead || !copy.gameObject.activeInHierarchy) return;
        if (BlockHitPrefab?.GetValue(copy) is GameObject prefab && prefab != null) {
            var flash = prefab.Spawn();
            flash.transform.position = new Vector3(x, y, 0f);
            flash.transform.eulerAngles = new Vector3(0f, 0f, angle);
        }

        if (HasAlternateInvincibleSound?.GetValue(copy) is true) {
            var source = copy.GetComponent<AudioSource>();
            if (AlternateInvincibleSound?.GetValue(copy) is AudioClip clip && clip != null && source != null) {
                source.PlayOneShot(clip);
            }
        } else if (RegularInvincibleAudio?.GetValue(copy) is AudioEvent audio) {
            audio.SpawnAndPlayOneShot(AudioPlayerPrefab?.GetValue(copy) as AudioSource, copy.transform.position);
        }

        copy.tinkTimer = 0.1f;
        if (LogsHealth) {
            Logger.Debug($"(coop) block shown: {copy.name} at ({x:0.##}, {y:0.##}), turned {angle}, frame {Time.frameCount}");
        }
    }

    /// <summary>
    /// Applies a health update from the network.
    /// Scene snapshots are applied as absolute HP,
    /// while live updates are merged as HP deltas
    /// so delayed packets do not overwrite local damage or healing.
    /// </summary>
    private void UpdateHealth(EntityNetworkData data, bool alreadyInSceneUpdate) {
        _hasPendingControlledHealCorrection = false;
        _hostHealthSeen = true;

        var previousHp = data.Packet.ReadInt();
        var newHp = data.Packet.ReadInt();
        var healthEpoch = data.Packet.ReadUInt();
        var stun = data.Packet.ReadFloat();
        var kind = data.Packet.ReadInt();

        if (alreadyInSceneUpdate) {
            ResetHealthOrderingForEpoch(TakeoverHealth.SnapshotEpoch(_lastReceivedHealthEpoch, healthEpoch), "in-scene update");
            ApplyHp(newHp, triggerHostDeath: false);
        } else {
            // Cache once; avoids re-evaluating the IsControlled check twice below on every packet
            var isControlled = IsControlled;

            if (healthEpoch < _lastReceivedHealthEpoch) {
                if (LogsHealth) {
                    Logger.Debug($"(coop) health dropped, older epoch: {EpochName()} {previousHp} to {newHp}, epoch " +
                                 $"{healthEpoch} against {_lastReceivedHealthEpoch} (sending {_currentHealthEpoch}), " +
                                 $"controlled {isControlled}, frame {UnityEngine.Time.frameCount}");
                }

                return;
            }

            if (healthEpoch > _lastReceivedHealthEpoch) {
                if (LogsHealth) {
                    Logger.Debug($"(coop) health epoch raised: {EpochName()} by a received change, " +
                                 $"{_currentHealthEpoch}/{_lastReceivedHealthEpoch} to {healthEpoch}, controlled {isControlled}, " +
                                 $"frame {UnityEngine.Time.frameCount}");
                }

                _lastReceivedHealthEpoch = healthEpoch;
                if (isControlled) {
                    _currentHealthEpoch = healthEpoch;
                }
            }

            // (coop) The change goes onto this game's current health, so a hit of its own that it has not sent yet
            // (its health below the last sent) stays, and the last sent moves only by the change, so the next frame
            // still sends that hit. A controlled copy's health above the last sent is not built on: its correction
            // puts such a rise back
            var merges = MergesChanges();
            var currentHp = !isControlled ? GetCurrentHp() : merges ? System.Math.Min(GetCurrentHp(), _lastHp) : _lastHp;
            var lastSent = _lastHp;
            var change = newHp - previousHp;
            if (!isControlled && change < 0 && _healthManager.Host != null) {
                // (coop) another player's hit landed in its game, with that stun: played here (see MissedHits)
                MissedHits.For(_healthManager.Host.GetInstanceID()).Landed(Time.unscaledTime, stun, kind, previousHp);
                // (coop, 0.7.1 hits) another player's damage tick: its events, before its drop, as the game's own tick
                if (HitKind.IsTick(kind) && SendsTicks()) TickEvents(_healthManager.Host);
            } else if (isControlled && change < 0 && _healthManager.Client != null && PlaysHostHits()) {
                // (coop) B's mirror: a hit that landed in the scene host's game (its own, or another player's it
                // played), shown here once, with no stun (the scene host's game runs the enemy); the copied swings no
                // longer show it, where the copy of the enemy trailed or two copies of a swing doubled (the Bone Flyer
                // Giant: 16 hit sounds for the host's 13 hits; Lace: one of 15 missing)
                MissedHits.For(_healthManager.Client.GetInstanceID()).Landed(Time.unscaledTime, 0f, kind, previousHp);
            }

            // (coop) a killing hit plays as a hit before the death it brings, as the game's own does (TakeDamage plays
            // its hit effects, then Die): PlayMissedHits plays only while the enemy lives, so the scene host's game
            // lost the flash, blood and sounds of each of another player's killing hits (NOTES 368)
            if (change < 0 && currentHp + change <= 0 && PlaysKillHits()) {
                var shown = isControlled ? _healthManager.Client : _healthManager.Host;
                if (shown != null) PlayMissedHits(shown);
            }

            var before = GetCurrentHp();
            // (coop, 0.7.4) read again: the hit or tick just played may have made its script add health
            if (!isControlled && HitsMoveScripts()) currentHp = before;
            ApplyHp(currentHp + change, triggerHostDeath: true, kind);
            if (isControlled) ShowBlueHeal(change);
            if (merges) {
                _lastHp = lastSent + change;
            }

            // (coop, 0.7 sounds A) a third player's killing hit: this game may be the one that takes the room over
            if (isControlled && HitKind.IsHit(kind) && GetCurrentHp() <= 0) _killPending = true;

            if (LogsHealth) {
                Logger.Debug($"(coop) health received: {previousHp} to {newHp} ({change}); here {before} to {GetCurrentHp()}, " +
                             $"last sent {lastSent} to {_lastHp}, controlled {isControlled}, stun {stun}, kind {kind}");
            }
        }
    }

    /// <summary>
    /// (coop, 0.7.4) What a tool's killing hit leaves (the Huntress's morsels) is readied by the hit itself in the game it
    /// landed in: another player's kill readied nothing in the scene host's game, and the scene host's kill nothing in the
    /// others. The scene host's game readies it by the kind of the hit it was sent, and a copy by what the scene host's death
    /// says it left, just before each dies; the game's own tests (the wish taken, dontDropMeat, a memory) stay.
    /// </summary>
    private static void QueueToolDrop(HealthManager enemy, int tool) {
        if (enemy.isDead || !HitKind.CarriesTool()) return;
        enemy.queuedDropItem.Reset();
        enemy.DieDropFling((ToolDamageFlags) tool, false);
        if (tool == 0) return;
        var left = enemy.queuedDropItem;
        Logger.Info($"(coop) {enemy.name} leaves for tool {tool}: {(left.isQueued ? $"{left.amount} {left.dropItem.name}" : "nothing")}");
    }

    /// <summary>(coop, 0.7.3) A blue enemy's copy leaves its healing to the scene host's game (BlueHeal).</summary>
    private static void OnBlueUpdate(Action<LifebloodState> orig, LifebloodState self) {
        var manager = self.healthManager;
        if (manager == null || !ByManager.TryGetValue(manager.GetInstanceID(), out var c)) {
            orig(self);
            return;
        }

        var copy = c._clientId == manager.GetInstanceID();
        if (!BlueHeal.HealsAlone(copy && c.IsControlled)) return;
        var before = manager.hp;
        orig(self);
        if (!copy && !c.IsControlled && BlueHeal.TellsNow(before, manager.hp)) c.SendHealth(manager);
    }

    /// <summary>(coop, 0.7.3) A corpse that picks its cries by its death's message (DeathCry): the numbers, and how many
    /// it gave.</summary>
    private sealed class Cry {
        public float X, Y, SpeedX, SpeedY;
        public int Given;
    }

    private static readonly ConditionalWeakTable<ActiveCorpse, Cry> Cries = new();

    /// <summary>(coop, 0.7.3) In both games, as a death's message goes out and as it comes in: the corpse's cries are picked
    /// by it. A fresh corpse cries first in its Start, after this; a pooled one has cried by now, and only its landing
    /// follows.</summary>
    private static void ShareCries(GameObject corpse, Vector2 at, Vector2 speed) {
        foreach (var body in corpse.GetComponentsInChildren<ActiveCorpse>(true)) {
            Cries.Remove(body);
            Cries.Add(body, new Cry { X = at.x, Y = at.y, SpeedX = speed.x, SpeedY = speed.y });
        }

        if (!DeathCry.SharesPieces() || BodyOf(corpse.transform) != corpse.transform) return;
        var broken = Breaks.GetOrCreateValue(corpse.transform);
        broken.Death = new Cry { X = at.x, Y = at.y, SpeedX = speed.x, SpeedY = speed.y };
        // one that breaks as it dies threw them in this frame, before its message: from where the scene host's died, and
        // again by that message
        if (broken.Frame != Time.frameCount || broken.Threw.Parent == null) return;
        broken.Threw.Parent.transform.position += (Vector3) (at - broken.From);
        _breaking = corpse.transform;
        try {
            FlingUtils.FlingChildren(broken.Threw, corpse.transform, Vector3.zero, broken.Depths);
        } finally {
            _breaking = null;
        }
    }

    /// <summary>(coop, 0.7.3) A corpse whose pieces fly alike in every game (DeathCry.Pieces): its death's message, and its
    /// latest throw, the frame of it and where the corpse was then.</summary>
    private sealed class Broken {
        public Cry? Death;
        public FlingUtils.ChildrenConfig Threw;
        public MinMaxFloat? Depths;
        public Vector2 From;
        public int Frame = -1;
    }

    private static readonly ConditionalWeakTable<Transform, Broken> Breaks = new();

    private delegate void FlingHook(FlingUtils.ChildrenConfig config, Transform from, Vector3 offset, MinMaxFloat? depths);

    /// <summary>(coop, 0.7.3) The corpse whose FlingChildrenOnStart throws just now: it names the pieces' own holder as the
    /// throw's place, which has left the corpse by then (a Clam Air's shell). (0.7.4) The script may sit on that holder (a
    /// Song Reed's, with the Fine Pin): its GetParentParent is what the holder hung on, a pooled corpse's too.</summary>
    private static Transform? _breaking;

    private static void OnFlingOnStart(Action<FlingChildrenOnStart> orig, FlingChildrenOnStart self) {
        var hung = self.GetParentParent();
        _breaking = hung != null ? hung : self.transform;
        try {
            orig(self);
        } finally {
            _breaking = null;
        }
    }

    /// <summary>(coop, 0.7.4) The corpse a part hangs on, or null: either of the game's two kinds, a Corpse or an
    /// ActiveCorpse (no kind of the other).</summary>
    private static Transform? BodyOf(Transform? part) {
        while (part != null && !part.TryGetComponent<Corpse>(out _) && !part.TryGetComponent<ActiveCorpse>(out _)) part = part.parent;
        return part;
    }

    /// <summary>(coop, 0.7.3) A corpse of any kind (CorpseChunker, CorpseRegular, FlingChildrenOnStart) throws its pieces: by
    /// its death's message once that is known, else kept for it (ShareCries).</summary>
    private static void OnCorpseBreaks(FlingHook orig, FlingUtils.ChildrenConfig config, Transform from, Vector3 offset,
        MinMaxFloat? depths) {
        _thrown = (config.Parent, Time.frameCount);
        var corpse = DeathCry.SharesPieces() ? BodyOf(_breaking != null ? _breaking : from) : null;
        if (corpse == null) {
            orig(config, from!, offset, depths);
            return;
        }

        var broken = Breaks.GetOrCreateValue(corpse);
        (broken.Threw, broken.Depths, broken.From, broken.Frame) = (config, depths, corpse.position, Time.frameCount);
        if (broken.Death is not { } death) {
            orig(config, from, offset, depths);
            return;
        }

        var own = UnityEngine.Random.state;
        UnityEngine.Random.InitState(DeathCry.Pick(death.X, death.Y, death.SpeedX, death.SpeedY, DeathCry.Pieces));
        try {
            orig(config, from, offset, depths);
            // (0.7.4) each piece's starting turn too: it drew its own as it was switched on, before the message was known
            foreach (var spin in config.Parent.GetComponentsInChildren<SpinSelf>()) {
                if (spin.RandomiseOnEnable) spin.transform.SetLocalRotation2D(UnityEngine.Random.Range(0, 360));
            }
        } finally {
            UnityEngine.Random.state = own;
        }
    }

    /// <summary>(coop, 0.7.3) A corpse's cry: the table's pick, pitch and volume by the death's message, and as if it were the
    /// table's first, since the two games' tables remember different picks before it.</summary>
    private static void OnCorpseVoice(Action<ActiveCorpse, RandomAudioClipTable> orig, ActiveCorpse self, RandomAudioClipTable table) {
        if (table == null || !Cries.TryGetValue(self, out var cry) || !DeathCry.Shares()) {
            orig(self, table!);
            return;
        }

        var own = UnityEngine.Random.state;
        UnityEngine.Random.InitState(DeathCry.Pick(cry.X, cry.Y, cry.SpeedX, cry.SpeedY, cry.Given++));
        table.previousClip = null;
        table.currentProbabilities = null;
        try {
            orig(self, table);
        } finally {
            UnityEngine.Random.state = own;
        }
    }

    /// <summary>(coop, 0.7.3) The scene host's blue enemy healed itself: its copy's glow and sound, as the game's own.</summary>
    private void ShowBlueHeal(int change) {
        var copy = _healthManager.Client;
        if (copy == null || copy.hp <= 0 || !copy.TryGetComponent<LifebloodState>(out var blue) ||
            blue.healEffect == null || !BlueHeal.Shows(change, blue.healAmount)) return;
        blue.healEffect.SetActive(false);
        blue.healEffect.SetActive(true);
        if (blue.spriteFlash != null) blue.spriteFlash.flashHealBlue();
    }

    /// <summary>
    /// (coop) In the scene host's game, another player's landed hits on this enemy (MissedHits), each played once as a
    /// hit plays: its flash, sound and stun (the stun it had in that player's game), never lethal, its health put back
    /// (that came with the other game's change). With GamePatcher.OnlyLandedHits (the ruling after the
    /// combined 0.3.15 gates) every landed hit plays at once, as copied swings no longer damage such an enemy here: they
    /// stunned where that player's swing had missed or been parried, and missed where it had landed, so Mossbone Mother
    /// staggered a friend hit early. Without it only those its copied swing missed play, Window after: her copy trailed
    /// her Swoop 2 to 4 units, so the friend's swings landed on the copy and their copied swings passed over her (the new
    /// 0.3.14 gate's boss_hits).
    /// </summary>
    private static void PlayMissedHits(HealthManager healthManager) {
        var due = MissedHits.For(healthManager.GetInstanceID()).DueHits(Time.unscaledTime, GamePatcher.OnlyLandedHits());
        for (var i = 0; i < due.Count && PlaysMissedHits() && MissedHits.Plays(healthManager.hp,
                 healthManager.hasSpecialDeath && HitsMoveScripts(), healthManager.isDead); i++) {
            // (coop) the drop's own kind of hit (HitKind); none for a drop no hit made: it showed no hit where it came
            var (attack, element, effects) = HitKind.Unpack(due[i].Kind);
            var played = HitKind.Plays();
            if (played && !HitKind.IsHit(due[i].Kind)) continue;
            var source = MissedHitSource.Of(NearestRemotePlayer(healthManager.transform.position),
                () => StandIn(healthManager.transform.position));
            var hit = new HitInstance {
                Source = source,
                AttackType = played ? (AttackTypes) attack : AttackTypes.Nail,
                NailElement = played ? (NailElements) element : NailElements.None,
                DamageDealt = 1,
                StunDamage = due[i].Stun,
                // the hit's way, from the player: one standing to her right hits leftward
                Direction = source != null && source.transform.position.x > healthManager.transform.position.x
                    ? 180f
                    : 0f,
                MagnitudeMultiplier = 1f,
                Multiplier = 1f,
                IsFirstHit = true,
                NonLethal = true,
                HitEffectsType = played ? (EnemyHitEffectsProfile.EffectsTypes) effects : EnemyHitEffectsProfile.EffectsTypes.Full,
                SilkGeneration = HitSilkGeneration.None
            };
            // (0.3.23) the hit landed in the hitter's game; an enemy here that blocks it now (its Spike or block begun
            // since) plays its own hit effects, not the block the game would make of it (BlockedHits.ReplaysEffectsOnly)
            var way = DirectionUtils.GetCardinalDirection(hit.GetActualDirection(healthManager.transform,
                HitInstance.TargetType.Regular));
            if (BlockedHits.ReplaysEffectsOnly(healthManager.IsBlockingByDirection(way, hit.AttackType, hit.SpecialType))) {
                HitPieces.Before = due[i].Before;
                try {
                    healthManager.GetComponent<IHitEffectReciever>()?.ReceiveHitEffect(hit);
                } finally {
                    HitPieces.Before = null;
                }

                // (0.4) its stun, as it stunned in the hitter's game: the game counts it only in its own Hit
                var stun = BlockedHits.StunOf(true, hit.StunDamage);
                if (stun > 0f) healthManager.ApplyStunDamage(stun);
                if (LogsHealth) {
                    Logger.Debug($"(coop) landed hit played as its effects, the enemy blocking: {healthManager.name}, " +
                                 $"frame {Time.frameCount}, stun {stun}");
                }

                continue;
            }

            var hp = healthManager.hp;
            HitPieces.Before = due[i].Before;
            try {
                healthManager.Hit(hit);
            } catch (Exception e) {
                // (coop, 0.7 hits) one hit that fails leaves the enemy's other hits and the rest of the update to play
                Logger.Error($"(coop) a replayed landed hit on {healthManager.name} failed: {e}");
            } finally {
                HitPieces.Before = null;
                healthManager.hp = HitsMoveScripts() ? MissedHits.Left(hp, healthManager.hp) : hp;
            }
        }
    }

    /// <summary>
    /// (coop, 0.7.4) Whether another player's hit moves the enemy's script as the player's own does: it plays at 0 health
    /// too where the enemy stays there, and the health the script adds on it stays (MissedHits.Plays, Left). Not inlined:
    /// phase_hits' twin skips it, and Grand Mother Silk's phases wait for a hit of the player who runs the room.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HitsMoveScripts() => true;

    /// <summary>(coop, 0.7 hits) MissedHitSource's stand-in: one hidden object kept across rooms, placed at the enemy, so
    /// the hit's effects come from its middle. It counts as another player's source (GamePatcher.IsRemotePlayerSource),
    /// as the hitter's own object would.</summary>
    private static GameObject? _standIn;

    internal static bool IsStandIn(GameObject? source) => source != null && source == _standIn;

    private static GameObject StandIn(Vector3 at) {
        if (_standIn == null) {
            _standIn = new GameObject("Coop Missed Hit Source");
            _standIn.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(_standIn);
        }

        _standIn.transform.position = at;
        return _standIn;
    }

    /// <summary>
    /// (coop) Whether this game runs that enemy (the scene host's original) and so takes its other players' hits from
    /// their games' health changes.
    /// </summary>
    internal static bool HostsHits(HealthManager manager) =>
        ByManager.TryGetValue(manager.GetInstanceID(), out var c) && c._hostId == manager.GetInstanceID() && !c.IsControlled;

    /// <summary>
    /// (coop) Whether this game shows another player's hits on that enemy from that player's landed hits: the scene
    /// host's original in the host's game (B), the copy in the others (B's mirror).
    /// </summary>
    internal static bool ShowsLandedHits(HealthManager manager) =>
        ByManager.TryGetValue(manager.GetInstanceID(), out var c) &&
        (c._hostId == manager.GetInstanceID() && !c.IsControlled || c._clientId == manager.GetInstanceID() && c.IsControlled);

    /// <summary>
    /// (coop) Whether a game that follows the scene host plays each of its health drops as a hit (B's mirror). Not
    /// inlined: boss_hits' twin skips it, which gives false: then the friend's game shows none of the host's hits.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool PlaysHostHits() => true;

    /// <summary>
    /// (coop) Whether a copy's death on the scene host's word leaves out the hit sounds this game's own killing hit
    /// played (KillSounds). Not inlined: copy_kill_sound's twin skips it, which gives false: then they play twice.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SkipsKillRepeats() => true;

    /// <summary>
    /// (coop) Whether another player's killing hit plays as a hit before the enemy dies. Not inlined: copy_kill_sound's
    /// twin skips it, which gives false: then the host's game plays the friend's kill as a death alone, and the friend's
    /// game the host's (its health change sent after the death).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool PlaysKillHits() => true;

    /// <summary>(coop) Whether that is this game's copy of an enemy the scene host's game runs (it dies on its word).</summary>
    internal static bool FollowsHost(HealthManager manager) =>
        ByManager.TryGetValue(manager.GetInstanceID(), out var c) && c._clientId == manager.GetInstanceID() && c.IsControlled;

    /// <summary>
    /// (coop) This game's own hit on that enemy (its own original in the scene host's game, its copy in another): its kind,
    /// sent with the drop it makes (HitKind). The note it replaced, or null when that enemy is not this game's own.
    /// </summary>
    internal static (int Kind, int Frame)? NoteOwnHit(HealthManager manager, HitInstance hit) {
        if (!ByManager.TryGetValue(manager.GetInstanceID(), out var c)) return null;
        var own = c._clientId == manager.GetInstanceID() && c.IsControlled ||
                  c._hostId == manager.GetInstanceID() && !c.IsControlled;
        if (!own) return null;
        var replaced = (c._pendingKind, c._pendingKindFrame);
        // (0.7.4) with the tool's flags, unless its source breaks items: the game drops nothing for its kills
        var tool = hit.Source != null && hit.Source.GetComponent<BreakItemsOnContact>() ? ToolDamageFlags.None : hit.ToolDamageFlags;
        c._pendingKind = HitKind.Pack((int) hit.AttackType, (int) hit.NailElement, (int) hit.HitEffectsType, (int) tool);
        c._pendingKindFrame = Time.frameCount;
        return replaced;
    }

    /// <summary>
    /// (coop, 0.7.1 hits) This game's own damage tick on that enemy (HealthManager.ApplyTagDamage: the friend's poison on
    /// its copy): its drop goes as a tick (HitKind.Tick), unless a hit noted just before goes with it.
    /// </summary>
    internal static void NoteOwnTick(HealthManager manager) {
        if (!ByManager.TryGetValue(manager.GetInstanceID(), out var c)) return;
        var own = c._clientId == manager.GetInstanceID() && c.IsControlled ||
                  c._hostId == manager.GetInstanceID() && !c.IsControlled;
        if (!own) return;
        c._pendingKind = HitKind.TickOver(c._pendingKind, c._pendingKindFrame, Time.frameCount);
        c._pendingKindFrame = Time.frameCount;
    }

    /// <summary>
    /// (coop, 0.7.1 hits) The events HealthManager.ApplyTagDamage sends its enemy, sent for another player's tick: it
    /// ticks only in that player's game and came here as a bare drop, so Moorwing's Stunned never took its 0.25 s off,
    /// with no Stun Hit or scream (row 32; probe 2026-12-21_011940-pair3: 0 of the friend's 10 ticks sent TOOK DAMAGE).
    /// </summary>
    private static void TickEvents(HealthManager host) {
        FSMUtility.SendEventToGameObject(host.gameObject, "TOOK TAG DAMAGE");
        FSMUtility.SendEventToGameObject(host.gameObject, "TOOK DAMAGE");
        var thread = host.GetComponent<BlackThreadState>();
        if (thread == null || !thread.IsInForcedSing) FSMUtility.SendEventToGameObject(host.gameObject, "SING DURATION END");
    }

    /// <summary>
    /// (coop, 0.7.1 hits) At a takeover, each damage tag with hits left (poison) on this game's copy goes onto the
    /// original with its hits left and its next hit's time, and comes off the copy. A player's poison lands on its own
    /// game's copy, and the copy is put away when that game takes the room over, so the rest of its ticks were lost
    /// (row 32's second half). Tags with none left last while their source touches the copy, so they stay. Each body's
    /// own taker is its HealthManager's field: the copy, an Instantiate of the original, also holds the original's, which
    /// GetComponent finds first and which never ticks (probe_tick_drop, 2026-12-21).
    /// </summary>
    private static void MoveTicks(HealthManager copy, HealthManager original) {
        var from = TakerRef(copy);
        var to = TakerRef(original);
        if (from == null || to == null || !from.IsTagged) return;
        foreach (var tagged in new List<KeyValuePair<DamageTag, DamageTagInfo>>(from.TaggedDamage)) {
            var (tag, info) = (tagged.Key, tagged.Value);
            if (tag == null || !TakeoverHealth.MovesTag(info.HitsLeft)) continue;
            to.AddDamageTagToStack(tag, info.HitsLeft);
            if (to.TaggedDamage.TryGetValue(tag, out var moved)) moved.NextHitTime = info.NextHitTime;
            for (var n = info.Stacked; n > 0; n--) from.RemoveDamageTagFromStack(tag);
            info.HitsLeft = 0; // listed until the hidden copy's next Tick: a later InitializeHost here skips it
            Logger.Info($"(coop) takeover: {tag.name} moved from {copy.name} to {original.name}, {info.HitsLeft} hits left, " +
                        $"the next in {info.NextHitTime - Time.timeAsDouble:0.00} s");
        }
    }

    /// <summary>(0.7.1 hits) The taker a HealthManager ticks (its Awake's).</summary>
    private static readonly HarmonyLib.AccessTools.FieldRef<HealthManager, TagDamageTaker> TakerRef =
        HarmonyLib.AccessTools.FieldRefAccess<HealthManager, TagDamageTaker>("tagDamageTaker");

    /// <summary>(0.7.1 hits) A takeover moves the copy's poison to the original. Not inlined: friend_ticks+takeover's twin
    /// skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool MovesTicks() => true;

    /// <summary>(0.7.1 hits) Another player's tick sends its events here. Not inlined: friend_ticks' twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SendsTicks() => true;

    /// <summary>(coop) The note a hit that took no health replaced, put back (HitNotes).</summary>
    internal static void PutBackOwnHit(HealthManager manager, (int Kind, int Frame) note) {
        if (ByManager.TryGetValue(manager.GetInstanceID(), out var c)) (c._pendingKind, c._pendingKindFrame) = note;
    }

    /// <summary>
    /// (coop) This game's enemy showed its block of a world object's hit (the scene host's) or its own hero's (0.3.22)
    /// (BlockedHits): the other games show theirs where
    /// its flash went (HealthManager.Invincible's place, by the hit's way and the enemy's box).
    /// </summary>
    internal static void SendBlockedHit(HealthManager manager, HitInstance hit) {
        if (!ByManager.TryGetValue(manager.GetInstanceID(), out var c)) return;
        var at = manager.transform.position;
        var box = manager.GetComponent<BoxCollider2D>();
        var (offset, size) = box != null ? (box.offset, box.size) : (Vector2.zero, Vector2.zero);
        var source = hit.Source != null ? hit.Source.transform.position : at;
        var way = DirectionUtils.GetCardinalDirection(hit.GetActualDirection(manager.transform, HitInstance.TargetType.Regular));
        var (x, y, angle) = BlockedHits.Flash(way, at.x, at.y, box != null, offset.x, offset.y, size.x, size.y,
            source.x, source.y);
        var data = ObjectPool<EntityNetworkData>.Get();
        data.Type = EntityComponentType.BlockedHit;
        data.Packet.Write(x);
        data.Packet.Write(y);
        data.Packet.Write(angle);
        c.SendData(data);
        if (LogsHealth) {
            Logger.Debug($"(coop) block sent: {manager.name} at ({x:0.##}, {y:0.##}), turned {angle}, frame {Time.frameCount}");
        }
    }

    /// <summary>(coop) A stun this game's own hit gave its copy of that enemy: sent with its next health change.</summary>
    internal static void AddOwnStun(HealthManager manager, float stun) {
        if (ByManager.TryGetValue(manager.GetInstanceID(), out var c) && c._clientId == manager.GetInstanceID() &&
            c.IsControlled) {
            c._pendingStun += stun;
        }
    }

    /// <summary>(coop) Whether this game plays another player's landed hits its copied swing missed.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool PlaysMissedHits() => true;

    /// <summary>
    /// (coop) Whether each health change this game sends and each it receives is logged, with this game's health and
    /// last sent before and after applying it. Off unless the test plugin (CoopQA) turns it on: the third 0.3.14 gate's
    /// Mossbone Mother staggered one friend hit early with all 15 of the friend's hits shown, and its cause needs each
    /// game's health changes.
    /// </summary>
    internal static bool LogsHealth;

    /// <summary>The nearest other player's object in this game to that place, or null if none. Not inlined: missed_gone
    /// skips it in the scene host's game, as if the hitter had left the room.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static GameObject? NearestRemotePlayer(Vector3 at) {
        var hero = HeroController.instance != null ? HeroController.instance.gameObject : null;
        GameObject? nearest = null;
        foreach (var player in PlayerTargetRegistry.GetTrackedPlayers()) {
            if (player == hero) continue;
            if (nearest == null ||
                (player.transform.position - at).sqrMagnitude < (nearest.transform.position - at).sqrMagnitude) {
                nearest = player;
            }
        }

        return nearest;
    }

    /// <summary>
    /// (coop) Whether the other game's change of health goes onto this game's current health, keeping a hit of its own
    /// not sent yet, rather than onto the health it last sent: that lost such a hit in both games when this game's copy
    /// follows the scene host's, and in the scene host's game kept it there unsent, so the two games' health differed.
    /// Not inlined: hit_merge's twin switches it off with a patch.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool MergesChanges() => true;

    /// <summary>
    /// Gets the health value from the locally active side of the entity.
    /// </summary>
    /// <returns>The current HP value.</returns>
    private int GetCurrentHp() {
        var healthManager = IsControlled ? _healthManager.Client : _healthManager.Host;
        return healthManager != null ? healthManager.hp : _lastHp;
    }

    /// <summary>
    /// Applies HP to both entity copies and optionally runs host death when a remote hit was lethal.
    /// </summary>
    /// <param name="newHp">The HP value to apply.</param>
    /// <param name="triggerHostDeath">Whether the scene host should run death when HP crosses zero.</param>
    /// <summary>(coop, 0.6 enemies A, 6c A) Whether this entity has taken a health update from the other game since it
    /// was made (<see cref="SetupHealth.KeepsHost"/>).</summary>
    private bool _hostHealthSeen;

    /// <summary>(coop, 0.7.1 hits, K5) A taken-over Jailer lets its caught player go: the catch's health and its
    /// "cannot be hit" come off the original (TakeoverStates.AfterCatch).</summary>
    public void LetCatchGo() {
        ApplyHp(TakeoverStates.HealthAfterCatch(GetCurrentHp()), triggerHostDeath: false);
        if (_healthManager.Host == null) return;
        _healthManager.Host.IsInvincible = false;
        _healthManager.Host.InvincibleFromDirection = 0;
    }

    private void ApplyHp(int newHp, bool triggerHostDeath, int kind = HitKind.None) {
        var before = GetCurrentHp();

        _lastHp = newHp;

        if (_healthManager.Host != null) {
            _healthManager.Host.hp = newHp;
        }

        if (_healthManager.Client != null) {
            _healthManager.Client.hp = newHp;
        }

        if (triggerHostDeath && !IsControlled && newHp <= 0 && _healthManager.Host != null &&
            MissedHits.Dies(before, newHp, before <= 0 && WaitsToDie(_healthManager.Host))) {
            if (before <= 0) Logger.Info($"(coop) a hit at {before} asks for {_healthManager.Host.name}'s death again");
            QueueToolDrop(_healthManager.Host, HitKind.Tool(kind));
            _healthManager.Host.Die(null, AttackTypes.Generic, true);
        }
    }

    /// <summary>(coop, 0.7.4) Whether an enemy left standing at 0 has a script whose present state itself waits for its
    /// death (ZERO HP), as HealthManager.Die sends it. Not inlined: a twin skips it, and Lost Lace emptied in her cross
    /// slash by the other players then stands at 0 until the player who runs the room hits her.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WaitsToDie(HealthManager enemy) =>
        enemy.hasSpecialDeath && !enemy.isDead &&
        (enemy.zeroHPEventOverride ? enemy.zeroHPEventOverride : enemy.gameObject).GetComponents<PlayMakerFSM>().Any(f =>
            f.enabled && f.Fsm.ActiveState is { } state && state.Transitions.Any(t => t.EventName == "ZERO HP"));

    /// <inheritdoc />
    public override void Destroy() {
        if (_hostDeathEffects != null) {
            _hostDeathEffects.CorpseEmitted -= OnHostCorpseEmitted;
        }

        if (_clientDeathEffects != null) {
            _clientDeathEffects.CorpseEmitted -= OnClientCorpseEmitted;
        }

        _healthManagerDieHook?.Dispose();
        _healthManagerDieHook = null;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdate;
        foreach (var id in new[] { _hostId, _clientId }) {
            if (ByManager.TryGetValue(id, out var c) && c == this) {
                ByManager.Remove(id);
            }
        }
    }
}
