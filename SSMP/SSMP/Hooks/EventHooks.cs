using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using GlobalEnums;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using SSMP.Ui;
using TeamCherry.Localization;

// ReSharper disable NotAccessedField.Local

namespace SSMP.Hooks;

/// <summary>
/// Static class that exposes simple to subscribe to events by using MonoDetour for the underlying hooking
/// functionality.
/// </summary>
public static class EventHooks {
    /// <summary>
    /// The binding flags for obtaining certain types for hooking.
    /// </summary>
    private const BindingFlags BindingFlags = System.Reflection.BindingFlags.Public |
                                              System.Reflection.BindingFlags.NonPublic |
                                              System.Reflection.BindingFlags.Instance;

    /// <summary>
    /// Hook for UIManager.Awake.
    /// </summary>
    private static Hook? _uiManagerAwakeHook;

    /// <summary>
    /// Hook for UIManager.SetState.
    /// </summary>
    private static Hook? _uiManagerSetStateHook;

    /// <summary>
    /// Hook for UIManager.UIGoToMainMenu.
    /// </summary>
    private static Hook? _uiManagerUIGoToMainMenuHook;

    /// <summary>
    /// Hook for UIManager.ReturnToMainMenu.
    /// </summary>
    private static Hook? _uiManagerReturnToMainMenuHook;

    /// <summary>
    /// (coop, 0.7.3) Hooks for GameManager.ReturnToMainMenu and GameManager.BeginSceneTransition (MenuReturn).
    /// </summary>
    private static Hook? _gameManagerReturnToMainMenuHook, _gameManagerBeginSceneTransitionHook;

    /// <summary>
    /// Hook for Language.Has.
    /// </summary>
    private static Hook? _languageHasHook;

    /// <summary>
    /// Hook for Language.Get.
    /// </summary>
    private static Hook? _languageGetHook;

    /// <summary>
    /// Hook for GameManager.StartNewGame.
    /// </summary>
    private static Hook? _gameManagerStartNewGameHook;

    /// <summary>
    /// Hook for GameManager.ContinueGame.
    /// </summary>
    private static Hook? _gameManagerContinueGameHook;

    /// <summary>
    /// Hook for GameManager.QuitGame.
    /// </summary>
    private static Hook? _gameManagerQuitGameHook;

    /// <summary>
    /// Hook for GameManager.SaveGame.
    /// </summary>
    private static Hook? _gameManagerSaveGameHook;

    /// <summary>
    /// Hook for tk2dSpriteAnimator.Play.
    /// </summary>
    private static Hook? _spriteAnimatorPlayHook;

    /// <summary>
    /// Hook for tk2dSpriteAnimator.WarpClipToLocalTime.
    /// </summary>
    private static Hook? _spriteAnimatorWarpClipToLocalTimeHook;

    /// <summary>
    /// Hook for tk2dSpriteAnimator.ProcessEvents.
    /// </summary>
    private static Hook? _spriteAnimatorProcessEventsHook;

    /// <summary>
    /// Hook for HeroController.Update.
    /// </summary>
    private static Hook? _heroControllerUpdateHook;

    /// <summary>
    /// Hook for HeroController.Die
    /// </summary>
    private static Hook? _heroControllerDieHook;

    /// <summary>
    /// Hook for HeroControllerUseLavaBell
    /// </summary>
    private static Hook? _heroControllerUseLavaBellHook;

    /// <summary>
    /// (coop) Hook for HeroAudioController.PlaySound, for the hero's run start.
    /// </summary>
    private static Hook? _heroAudioPlaySoundHook;

    /// <summary>
    /// (coop) Hook for HeroAudioController.PlayFootstep, for the hero's footsteps.
    /// </summary>
    private static Hook? _heroAudioPlayFootstepHook;
    private static Hook? _heartGetUpHook;
    private static Hook? _nailClashHook;
    private static Hook? _itemGetReactionHook;
    private static Hook? _heroTakeDamageHook;
    private static Hook? _heroSpecialDamageHook;
    private static Hook? _hitOneShotHook;
    private static Hook? _hazardDeathHook;

    /// <summary>
    /// (coop) This game's hero reacted to an item it got (CollectableItemHeroReaction; ItemGetReaction): the effect info.
    /// </summary>
    public static event Action<byte[]>? ItemGetReacted;

    /// <summary>
    /// (coop, 0.7.1 looks) This game's hero was hit (HeroController.TakeDamage or DoSpecialDamage; HitBurst): the effect
    /// info of what the hit played, once its outermost damage call ends. A hit that played nothing raises nothing.
    /// </summary>
    public static event Action<byte[]>? HeroHitBurst;

    private static int _hitDepth;
    private static Game.Client.HitBurst.Kinds _hitKinds;
    private static float _hitAngle;

    private static readonly FieldInfo? AfterDamageEffects =
        typeof(HeroController).GetField("afterDamageEffectsPrefab", BindingFlags);

    private static readonly FieldInfo? PlayedRunStart =
        typeof(HeroAudioController).GetField("playedRunStart", System.Reflection.BindingFlags.Instance |
                                                               System.Reflection.BindingFlags.NonPublic);

    private static readonly FieldInfo? PlayedWalkStart =
        typeof(HeroAudioController).GetField("playedWalkStart", System.Reflection.BindingFlags.Instance |
                                                                System.Reflection.BindingFlags.NonPublic);

    /// <summary>
    /// Hook for GameMap.PositionCompassAndCorpse.
    /// </summary>
    private static Hook? _gameMapPositionCompassAndCorpseHook;

    /// <summary>
    /// Hook for GameMap.CloseQuickMap.
    /// </summary>
    private static Hook? _gameMapCloseQuickMapHook;

    /// <summary>
    /// Hook for ToolItemManager.SetEquippedCrest.
    /// </summary>
    private static Hook? _toolItemManagerSetEquippedCrestHook;

    /// <summary>
    /// Hook for <see cref="CameraLockArea"/>.<see cref="CameraLockArea.Awake"/>.
    /// </summary>
    private static Hook? _cameraLockAreaAwakeHook;

    /// <summary>
    /// Hooks for InteractableBase.AddInside.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> InteractableBaseAddInsideHooks = new();

    /// <summary>
    /// Hooks for InteractableBase.LocalAddInside.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> InteractableBaseLocalAddInsideHooks = new();

    /// <summary>
    /// Hooks for TransitionPoint.OnTriggerEnter2D.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> TransitionPointOnTriggerEnter2DHooks = new();

    /// <summary>
    /// Hooks for TransitionPoint.OnTriggerStay2D.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> TransitionPointOnTriggerStay2DHooks = new();

    /// <summary>
    /// Event that is called after UIManager.SetState is called.
    /// </summary>
    public static event Action<UIManager, UIState>? UIManagerSetState;

    /// <summary>
    /// Event that is called after UIManager.UIGoToMainMenu is called.
    /// </summary>
    public static event Action? UIManagerUIGoToMainMenu;

    /// <summary>
    /// Event that is called when UIManager.ReturnToMainMenu is called, unless the game refuses that quit.
    /// </summary>
    public static event Action? UIManagerReturnToMainMenu;

    /// <summary>
    /// Event that is called when Language.Has is called. Can be used to modify the return value of the call.
    /// </summary>
    public static event Func<string, string, bool?>? LanguageHas;

    /// <summary>
    /// Event that is called when Language.Get is called. Can be used to modify the return value of the call.
    /// </summary>
    public static event Func<string, string, string?>? LanguageGet;

    /// <summary>
    /// Event that is called when GameManager.StartNewGame is called.
    /// </summary>
    public static event Action? GameManagerStartNewGame;

    /// <summary>
    /// Event that is called when GameManager.ContinueGame is called.
    /// </summary>
    public static event Action? GameManagerContinueGame;

    /// <summary>
    /// Event that is called before GameManager.QuitGame is called.
    /// </summary>
    public static event Action? GameManagerQuitGame;

    /// <summary>
    /// Event that is called when GameManager.SaveGame is called.
    /// </summary>
    public static event Action<int>? GameManagerSaveGame;

    /// <summary>
    /// Event that is called when tk2dSpriteAnimator.Play is called.
    /// </summary>
    public static event Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float, float>? SpriteAnimatorPlay;

    /// <summary>
    /// Event that is called when tk2dSpriteAnimator.WarpClipToLocalTime is called.
    /// </summary>
    public static event Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float>? SpriteAnimatorWarpClipToLocalTime;

    /// <summary>
    /// Event that is called when tk2dSpriteAnimator.ProcessEvents is called.
    /// </summary>
    public static event Action<tk2dSpriteAnimator, int, int, int>? SpriteAnimatorProcessEvents;

    /// <summary>
    /// Event that is called when HeroController.Update is called.
    /// </summary>
    public static event Action<HeroController>? HeroControllerUpdate;

    /// <summary>
    /// Event that executes when HeroController.Die is called
    /// The first parameter is nonLethal, the second is frostDeath.
    /// </summary>
    public static event Action<bool, bool>? HeroControllerDie;

    /// <summary>
    /// Event that is called when HeroController.UseLavaBell is called.
    /// </summary>
    public static event Action? UseLavaBell;

    /// <summary>
    /// (coop) Event that is called when this game's hero plays her run start (<see cref="Game.Client.HeroSteps"/>).
    /// </summary>
    public static event Action? HeroRunStart;

    /// <summary>
    /// (coop) Event that is called when this game's hero plays a footstep (HeroAudioController.OnPlayFootstep fired).
    /// </summary>
    public static event Action? HeroFootstep;

    /// <summary>
    /// (coop) This game's Silk Heart played one of its hero's get-up clip tables (HeartGetUp): the effect info of the
    /// play (its state and action).
    /// </summary>
    public static event Action<byte[]>? HeartGetUpPlayed;

    /// <summary>(coop, 0.7.1) This game's hero parried an enemy's blade (NeedleParry): the effect info.</summary>
    public static event Action<byte[]>? HeroParried;

    /// <summary>
    /// Event that is called when GameMap.PositionCompassAndCorpse is called.
    /// </summary>
    public static event Action<GameMap>? GameMapPositionCompassAndCorpse;

    /// <summary>
    /// Event that is called when GameMap.CloseQuickMap is called.
    /// </summary>
    public static event Action<GameMap>? GameMapCloseQuickMap;

    /// <summary>
    /// Event that is called when ToolItemManager.SetEquippedCrest is called.
    /// </summary>
    public static event Action<Action<string>, string>? ToolItemManagerSetEquippedCrest;

    /// <summary>
    /// Event that is called when <see cref="CameraLockArea"/>.<see cref="CameraLockArea.Awake"/> is called.
    /// </summary>
    public static event Action<CameraLockArea>? CameraLockAreaAwake;

    /// <summary>
    /// Event that is called when the IL for InteractableBase.AddInside is generated.
    /// </summary>
    public static event Action<ILContext>? InteractableBaseAddInsideIL {
        add => AddIlHookEvent(
            value,
            typeof(InteractableBase).GetMethod(nameof(InteractableBase.AddInside), BindingFlags),
            InteractableBaseAddInsideHooks
        );
        remove => RemoveIlHookEvent(value, InteractableBaseAddInsideHooks);
    }

    /// <summary>
    /// Event that is called when the IL for InteractableBase.LocalAddInside is generated.
    /// </summary>
    public static event Action<ILContext>? InteractableBaseLocalAddInsideIL {
        add => AddIlHookEvent(
            value,
            typeof(InteractableBase).GetMethod(nameof(InteractableBase.LocalAddInside), BindingFlags),
            InteractableBaseLocalAddInsideHooks
        );
        remove => RemoveIlHookEvent(value, InteractableBaseLocalAddInsideHooks);
    }

    /// <summary>
    /// Event that is called when the IL for TransitionPoint.OnTriggerEnter2D is generated.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    public static event Action<ILContext>? TransitionPointOnTriggerEnter2DIL {
        add => AddIlHookEvent(
            value,
            typeof(TransitionPoint).GetMethod(nameof(TransitionPoint.OnTriggerEnter2D), BindingFlags),
            TransitionPointOnTriggerEnter2DHooks
        );
        remove => RemoveIlHookEvent(value, TransitionPointOnTriggerEnter2DHooks);
    }

    /// <summary>
    /// Event that is called when the IL for TransitionPoint.OnTriggerStay2D is generated.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    public static event Action<ILContext>? TransitionPointOnTriggerStay2DIL {
        add => AddIlHookEvent(
            value,
            typeof(TransitionPoint).GetMethod(nameof(TransitionPoint.OnTriggerStay2D), BindingFlags),
            TransitionPointOnTriggerStay2DHooks
        );
        remove => RemoveIlHookEvent(value, TransitionPointOnTriggerStay2DHooks);
    }

    /// <summary>
    /// Initializes all the hooks. 
    /// </summary>
    internal static void Initialize() {
        _uiManagerAwakeHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.Awake), BindingFlags),
            OnUIManagerAwake
        );

        _uiManagerSetStateHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.SetState)),
            OnUIManagerSetState
        );
        _uiManagerUIGoToMainMenuHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.UIGoToMainMenu)),
            OnUIManagerUIGoToMainMenu
        );
        _uiManagerReturnToMainMenuHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.ReturnToMainMenu)),
            OnUIManagerReturnToMainMenu
        );
        _gameManagerReturnToMainMenuHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.ReturnToMainMenu)),
            OnGameManagerReturnToMainMenu
        );
        _gameManagerBeginSceneTransitionHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.BeginSceneTransition)),
            OnGameManagerBeginSceneTransition
        );

        _gameManagerStartNewGameHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.StartNewGame)),
            OnGameManagerStartNewGame
        );
        _gameManagerContinueGameHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.ContinueGame)),
            OnGameManagerContinueGame
        );
        _gameManagerQuitGameHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.QuitGame)),
            OnGameManagerQuitGame
        );
        _gameManagerSaveGameHook = new Hook(
            typeof(GameManager).GetMethod(
                nameof(GameManager.SaveGame),
                BindingFlags,
                null,
                [typeof(int), typeof(Action<bool>), typeof(bool), typeof(AutoSaveName)],
                null
            ),
            OnGameManagerSaveGame
        );

        _spriteAnimatorPlayHook = new Hook(
            typeof(tk2dSpriteAnimator).GetMethod(
                nameof(tk2dSpriteAnimator.Play),
                [typeof(tk2dSpriteAnimationClip), typeof(float), typeof(float)]
            ),
            OnSpriteAnimatorPlay
        );
        _spriteAnimatorWarpClipToLocalTimeHook = new Hook(
            typeof(tk2dSpriteAnimator).GetMethod(
                nameof(tk2dSpriteAnimator.WarpClipToLocalTime),
                BindingFlags
            ),
            OnSpriteAnimatorWarpClipToLocalTime
        );
        _spriteAnimatorProcessEventsHook = new Hook(
            typeof(tk2dSpriteAnimator).GetMethod(
                nameof(tk2dSpriteAnimator.ProcessEvents),
                BindingFlags
            ),
            OnSpriteAnimatorProcessEvents
        );

        _heroControllerUpdateHook = new Hook(
            typeof(HeroController).GetMethod(nameof(HeroController.Update), BindingFlags),
            OnHeroControllerUpdate
        );

        _heroControllerDieHook = new Hook(
            typeof(HeroController).GetMethod(nameof(HeroController.Die), BindingFlags),
            OnHeroControllerDie
        );

        _heroControllerUseLavaBellHook = new Hook(
            typeof(HeroController).GetMethod(nameof(HeroController.UseLavaBell), BindingFlags),
            OnUseLavaBell
        );

        _heroAudioPlaySoundHook = new Hook(
            typeof(HeroAudioController).GetMethod(nameof(HeroAudioController.PlaySound), BindingFlags),
            OnHeroAudioPlaySound
        );
        _itemGetReactionHook = new Hook(
            typeof(CollectableItemHeroReaction).GetMethod("InternalDoReaction", BindingFlags),
            OnItemGetReaction
        );
        _heroTakeDamageHook = new Hook(
            typeof(HeroController).GetMethod(nameof(HeroController.TakeDamage), BindingFlags),
            OnHeroTakeDamage
        );
        _heroSpecialDamageHook = new Hook(
            typeof(HeroController).GetMethod("DoSpecialDamage", BindingFlags),
            OnHeroSpecialDamage
        );
        _hazardDeathHook = new Hook(
            typeof(HeroController).GetMethod("DieFromHazard", BindingFlags),
            OnHeroDieFromHazard
        );
        _hitOneShotHook = new Hook(
            typeof(RandomAudioClipTableExtensions).GetMethod(nameof(RandomAudioClipTableExtensions.SpawnAndPlayOneShot),
                [typeof(RandomAudioClipTable), typeof(UnityEngine.AudioSource), typeof(UnityEngine.Vector3), typeof(bool),
                    typeof(float), typeof(Action)]),
            OnHitOneShot
        );
        _nailClashHook = new Hook(
            typeof(DamageHero).GetMethod("NailClash", BindingFlags),
            OnDamageHeroNailClash
        );
        _heartGetUpHook = new Hook(
            typeof(HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable).GetMethod(
                nameof(HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable.OnEnter), BindingFlags),
            OnPlayRandomAudioClipTable
        );
        _heroAudioPlayFootstepHook = new Hook(
            typeof(HeroAudioController).GetMethod(nameof(HeroAudioController.PlayFootstep), BindingFlags),
            OnHeroAudioPlayFootstep
        );

        _gameMapPositionCompassAndCorpseHook = new Hook(
            typeof(GameMap).GetMethod(nameof(GameMap.PositionCompassAndCorpse)),
            OnGameMapPositionCompassAndCorpse
        );
        _gameMapCloseQuickMapHook = new Hook(
            typeof(GameMap).GetMethod(nameof(GameMap.CloseQuickMap)),
            OnGameMapCloseQuickMap
        );

        _toolItemManagerSetEquippedCrestHook = new Hook(
            typeof(ToolItemManager).GetMethod(nameof(ToolItemManager.SetEquippedCrest)),
            OnToolItemManagerSetEquippedCrest
        );

        _cameraLockAreaAwakeHook = new Hook(
            typeof(CameraLockArea).GetMethod(nameof(CameraLockArea.Awake), BindingFlags),
            OnCameraLockAreaAwake
        );
    }

    /// <summary>
    /// Add a subscriber to an IL Hook event with the given value for the event subscription and the given dictionary
    /// that backs the subscriptions.
    /// </summary>
    /// <param name="value">The action to invoke for modifying the IL.</param>
    /// <param name="methodBase">The method base to IL hook.</param>
    /// <param name="backingDict">The dictionary containing subscriptions for this event.</param>
    private static void AddIlHookEvent(
        Action<ILContext>? value,
        MethodBase? methodBase,
        Dictionary<Action<ILContext>, ILHook> backingDict
    ) {
        if (value == null || methodBase == null) {
            return;
        }

        if (backingDict.TryGetValue(value, out var hook)) {
            hook.Dispose();
        }

        backingDict[value] = new ILHook(
            methodBase,
            value.Invoke
        );
    }

    /// <summary>
    /// Remove a subscriber from an IL Hook event with the given value for the event subscription and the given
    /// dictionary that backs the subscriptions.
    /// </summary>
    /// <param name="value">The action that was used for modifying the IL.</param>
    /// <param name="backingDict">The dictionary containing subscriptions for this event.</param>
    private static void RemoveIlHookEvent(
        Action<ILContext>? value,
        Dictionary<Action<ILContext>, ILHook> backingDict
    ) {
        if (value == null) {
            return;
        }

        if (backingDict.TryGetValue(value, out var hook)) {
            hook.Dispose();
            backingDict.Remove(value);
        }
    }

    private static void OnUIManagerAwake(Action<UIManager> orig, UIManager self) {
        orig(self);

        _languageHasHook = new Hook(
            typeof(Language).GetMethod("Has", [typeof(string), typeof(string)]),
            OnLanguageHas
        );
        _languageGetHook = new Hook(
            typeof(Language).GetMethod("Get", [typeof(string), typeof(string)]),
            OnLanguageGet
        );
    }

    private static void OnUIManagerSetState(Action<UIManager, UIState> orig, UIManager self, UIState state) {
        orig(self, state);

        UIManagerSetState?.Invoke(self, state);
    }

    private static void OnUIManagerUIGoToMainMenu(Action<UIManager> orig, UIManager self) {
        orig(self);

        UIManagerUIGoToMainMenu?.Invoke();
    }

    private static IEnumerator OnUIManagerReturnToMainMenu(Func<UIManager, IEnumerator> orig, UIManager self) {
        if (!QuitRefused()) UIManagerReturnToMainMenu?.Invoke();

        return orig(self);
    }

    /// <summary>
    /// (coop, 0.7.3) Whether the game refuses a quit now, by UIManager.ReturnToMainMenu's own test: a pause menu opened
    /// before a scene keeps the button that the scene takes away. The session goes on then, as the game does.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // quit_refused's twin switches it off with a patch (it then reads false)
    public static bool QuitRefused() {
        var data = GameManager.instance.playerData;
        return data.disablePause || data.disableSaveQuit;
    }

    private static IEnumerator OnGameManagerReturnToMainMenu(
        Func<GameManager, bool, Action<bool>?, bool, bool, IEnumerator> orig,
        GameManager self,
        bool willSave,
        Action<bool>? callback,
        bool isEndGame,
        bool forceMainMenu
    ) {
        // (coop, 0.7.4) from the end of a Steel Soul run or an ending the game goes back to the menu without UIManager: hosting
        // would go on there, and a new game begun next would be in the old session
        if (isEndGame || MenuReturn.IsGamesEnd(self.sceneName)) UIManagerReturnToMainMenu?.Invoke();

        return MenuReturn.Track(self, orig(self, willSave, saved => {  // called right before the quit room is asked for
            MenuReturn.Begin(self);
            callback?.Invoke(saved);
        }, isEndGame, forceMainMenu));
    }

    private static void OnGameManagerBeginSceneTransition(
        Action<GameManager, GameManager.SceneLoadInfo> orig,
        GameManager self,
        GameManager.SceneLoadInfo info
    ) {
        if (MenuReturn.Leaving(self) && MenuReturn.StopsDoors()) {
            Logging.Logger.Info($"(coop) On the way to the menu: the way to {info.SceneName} loads nothing");
            return;
        }

        orig(self, info);
    }

    private static bool OnLanguageHas(Func<string, string, bool> orig, string key, string sheet) {
        var result = LanguageHas?.Invoke(key, sheet);
        return result ?? orig(key, sheet);
    }

    private static string OnLanguageGet(Func<string, string, string> orig, string key, string sheet) {
        var result = LanguageGet?.Invoke(key, sheet);
        return result ?? orig(key, sheet);
    }

    private static void OnGameManagerStartNewGame(
        Action<GameManager, bool, bool> orig,
        GameManager self,
        bool permaDeathMode,
        bool bossRushMode
    ) {
        orig(self, permaDeathMode, bossRushMode);

        GameManagerStartNewGame?.Invoke();
    }

    private static void OnGameManagerContinueGame(Action<GameManager> orig, GameManager self) {
        orig(self);

        GameManagerContinueGame?.Invoke();
    }

    private static IEnumerator OnGameManagerQuitGame(Func<GameManager, IEnumerator> orig, GameManager self) {
        GameManagerQuitGame?.Invoke();

        return orig(self);
    }

    private static void OnGameManagerSaveGame(
        Action<GameManager, int, Action<bool>, bool, AutoSaveName> orig,
        GameManager self,
        int saveSlot,
        Action<bool> ogCallback,
        bool withAutoSave,
        AutoSaveName autoSaveName
    ) {
        orig(self, saveSlot, ogCallback, withAutoSave, autoSaveName);

        try {
            GameManagerSaveGame?.Invoke(saveSlot);
        } catch (Exception e) {
            Logging.Logger.Error($"Exception thrown in GameManagerSaveGame event:\n{e}");
        }
    }

    private static void OnSpriteAnimatorPlay(
        Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float, float> orig,
        tk2dSpriteAnimator self,
        tk2dSpriteAnimationClip clip,
        float clipStartTime,
        float overrideFps
    ) {
        orig(self, clip, clipStartTime, overrideFps);

        SpriteAnimatorPlay?.Invoke(self, clip, clipStartTime, overrideFps);
    }

    private static void OnSpriteAnimatorWarpClipToLocalTime(
        Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float> orig,
        tk2dSpriteAnimator self,
        tk2dSpriteAnimationClip clip,
        float time
    ) {
        orig(self, clip, time);

        SpriteAnimatorWarpClipToLocalTime?.Invoke(self, clip, time);
    }

    private static void OnSpriteAnimatorProcessEvents(
        Action<tk2dSpriteAnimator, int, int, int> orig,
        tk2dSpriteAnimator self,
        int start,
        int last,
        int direction
    ) {
        orig(self, start, last, direction);

        SpriteAnimatorProcessEvents?.Invoke(self, start, last, direction);
    }

    private static void OnHeroControllerUpdate(Action<HeroController> orig, HeroController self) {
        orig(self);

        HeroControllerUpdate?.Invoke(self);
    }

    private static IEnumerator OnHeroControllerDie(
        Func<HeroController, bool, HeroController.DeathTypes, IEnumerator> orig,
        HeroController self,
        bool nonLethal,
        HeroController.DeathTypes deathType
    ) {
        // (coop, 0.7 update) the game's 1.1 build passes a death type (Normal, Frost, Salt) where it passed frostDeath
        var death = orig(self, nonLethal, deathType);
        // (coop, 0.7.2) an add-on may hold a death back (a downed player waits for a friend) and hands back a routine of
        // its own: nobody died. The game's own runs from its first step on, after this
        if (death.GetType().DeclaringType == typeof(HeroController)) {
            HeroControllerDie?.Invoke(nonLethal, deathType == HeroController.DeathTypes.Frost);
        }

        // (coop, 0.7.3) what shows this player's death has their dress's colour too
        return Game.Client.Dress.OwnDeath(death, self,
            self.GetHeroDeathPrefab(nonLethal, self.gm.IsMemoryScene(), deathType));
    }

    private static void OnUseLavaBell(Action<HeroController> orig, HeroController self) {
        orig(self);

        UseLavaBell?.Invoke();
    }

    private static void OnHeroAudioPlaySound(
        Action<HeroAudioController, GlobalEnums.HeroSounds, bool> orig,
        HeroAudioController self,
        GlobalEnums.HeroSounds soundEffect,
        bool playVibration
    ) {
        if (_hitDepth > 0 && soundEffect == GlobalEnums.HeroSounds.TAKE_HIT) _hitKinds |= Game.Client.HitBurst.Kinds.TakeHit;
        var start = soundEffect == GlobalEnums.HeroSounds.FOOTSTEPS_WALK ? PlayedWalkStart : PlayedRunStart;
        var footsteps = soundEffect is GlobalEnums.HeroSounds.FOOTSTEPS_RUN or GlobalEnums.HeroSounds.FOOTSTEPS_WALK;
        var before = footsteps && start?.GetValue(self) is true;

        orig(self, soundEffect, playVibration);

        if (!footsteps || HeroRunStart == null) return;
        var hero = self.GetComponent<HeroController>();
        if (Game.Client.HeroSteps.RunStarted(true, before, start?.GetValue(self) is true,
                hero != null && hero.cState.transitioning)) {
            HeroRunStart.Invoke();
        }
    }

    private static void OnHeroTakeDamage(
        Action<HeroController, UnityEngine.GameObject, GlobalEnums.CollisionSide, int, GlobalEnums.HazardType,
            GlobalEnums.DamagePropertyFlags, bool> orig,
        HeroController self, UnityEngine.GameObject go, GlobalEnums.CollisionSide side, int amount,
        GlobalEnums.HazardType hazard, GlobalEnums.DamagePropertyFlags flags, bool playWoundAudio
    ) {
        if (Game.Client.HitBurst.Refused(self.CanTakeDamage(), hazard is GlobalEnums.HazardType.ENEMY
                or GlobalEnums.HazardType.NON_HAZARD or GlobalEnums.HazardType.EXPLOSION)) {
            orig(self, go, side, amount, hazard, flags, playWoundAudio);
            return;
        }

        var before = HitBursts(self);
        _hitDepth++;
        try {
            orig(self, go, side, amount, hazard, flags, playWoundAudio);
        } finally {
            EndHit(self, before, false);
        }
    }

    private static void OnHeroSpecialDamage(
        Action<HeroController, int, bool, string, bool, bool, bool, HeroController.DeathTypes> orig, HeroController self,
        int amount, bool playEffects, string damageEvent, bool canDie, bool allowFracturedMaskBreak, bool justTakeHealth,
        HeroController.DeathTypes deathType
    ) {
        var before = HitBursts(self);
        _hitDepth++;
        try {
            orig(self, amount, playEffects, damageEvent, canDie, allowFracturedMaskBreak, justTakeHealth, deathType);
        } finally {
            EndHit(self, before, playEffects && deathType == HeroController.DeathTypes.Frost);
        }
    }

    /// <summary>How many of each of the hero's hit bursts are out of the pool now (each spawn adds one), then its
    /// hazard deaths' prefabs (DieFromHazard spawns one before its first yield, inside TakeDamage).</summary>
    private static int[] HitBursts(HeroController hero) => Game.Client.HitBurst.Counts(
        PoolSpawned(ObjectPool.instance).Values, [
            hero.takeHitSingleEffectPrefab, hero.takeHitDoubleEffectPrefab, hero.takeHitDoubleBlackThreadEffectPrefab,
            hero.takeHitDoubleFlameEffectPrefab, AfterDamageEffects?.GetValue(hero) as UnityEngine.GameObject,
            ..Animation.Effects.HitBurstEffect.Deaths(hero)
        ]);

    /// <summary>The pool's list of what is out: each object and the prefab it came from.</summary>
    private static readonly HarmonyLib.AccessTools.FieldRef<ObjectPool, Dictionary<UnityEngine.GameObject, UnityEngine.GameObject>>
        PoolSpawned = HarmonyLib.AccessTools.FieldRefAccess<ObjectPool, Dictionary<UnityEngine.GameObject, UnityEngine.GameObject>>(
            "spawnedObjects");

    /// <summary>The hazard's angle of a hazard death in a hit (its spikes turn by it).</summary>
    private static System.Collections.IEnumerator OnHeroDieFromHazard(
        Func<HeroController, GlobalEnums.HazardType, float, System.Collections.IEnumerator> orig, HeroController self,
        GlobalEnums.HazardType hazardType, float angle
    ) {
        if (_hitDepth > 0) _hitAngle = angle;
        return Game.Client.Dress.OwnDeath(orig(self, hazardType, angle), self, Animation.Effects.HitBurstEffect.Deaths(self));
    }

    private static void EndHit(HeroController hero, int[] before, bool frost) {
        var after = HitBursts(hero);
        _hitKinds |= Game.Client.HitBurst.Of(after[0] - before[0], after[1] - before[1], after[2] - before[2],
            after[3] - before[3], after[4] - before[4], false, false, false, frost);
        if (--_hitDepth > 0) return;
        var kinds = _hitKinds;
        _hitKinds = Game.Client.HitBurst.Kinds.None;
        byte death = 0;
        for (var i = 5; i < after.Length && death == 0; i++)
            if (after[i] > before[i]) death = (byte) (i - 4);
        var angle = _hitAngle;
        _hitAngle = 0f;
        if (Game.Client.HitBurst.Sends() &&
            Game.Client.HitBurst.Info(kinds, death, angle, hero.transform.localScale.x < 0f) is { } info) {
            HeroHitBurst?.Invoke(info);
        }
    }

    /// <summary>The hit's wound sound (woundAudioTable, woundHeavyAudioTable or woundFrostAudioTable), while a hit runs,
    /// when the table let it play (its own wait and priority can refuse it, and then it plays at no copy either).</summary>
    private static UnityEngine.AudioSource OnHitOneShot(
        Func<RandomAudioClipTable, UnityEngine.AudioSource, UnityEngine.Vector3, bool, float, Action,
            UnityEngine.AudioSource> orig,
        RandomAudioClipTable table, UnityEngine.AudioSource prefab, UnityEngine.Vector3 position, bool forcePlay,
        float volume, Action onRecycled
    ) {
        var played = orig(table, prefab, position, forcePlay, volume, onRecycled);
        if (played != null && HeroController.SilentInstance is { } own && table == own.woundAudioTable) _woundPlayed = true;
        if (_hitDepth > 0 && played != null && table != null && HeroController.SilentInstance is { } hero) {
            if (table == hero.woundAudioTable) _hitKinds |= Game.Client.HitBurst.Kinds.Wound;
            else if (table == hero.woundHeavyAudioTable) _hitKinds |= Game.Client.HitBurst.Kinds.WoundHeavy;
            else if (table == hero.woundFrostAudioTable) _hitKinds |= Game.Client.HitBurst.Kinds.WoundFrost;
            else if (table == hero.hazardDamageAudioTable) _hitKinds |= Game.Client.HitBurst.Kinds.HazardSound;
        }

        return played;
    }

    /// <summary>Whether the hero's wound sound played since the last PlayRandomAudioClipTable began.</summary>
    private static bool _woundPlayed;

    private static void OnItemGetReaction(
        Action<CollectableItemHeroReaction, UnityEngine.Vector2?, bool> orig, CollectableItemHeroReaction self, UnityEngine.Vector2? effectOffset,
        bool smallEffect
    ) {
        orig(self, effectOffset, smallEffect);
        var offset = effectOffset ?? UnityEngine.Vector2.zero;
        if (Game.Client.ItemGetReaction.Info(smallEffect, offset.x, offset.y) is { } info) ItemGetReacted?.Invoke(info);
    }

    private static void OnPlayRandomAudioClipTable(
        Action<HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable> orig,
        HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable self
    ) {
        _woundPlayed = false;
        orig(self);
        // (coop, 0.7.2, NOTES 3186) the hero's cry of a hit no TakeDamage plays: a multi-hit's, by the hero's own state
        // machine, or a grab's (the Swamp Barnacle's first bite), by one an enemy's runs inside its own (RunFSM), whose
        // actions no entity sends. An enemy's own action is not one: it is sent as the enemy's (EntityFsmActions).
        if (_woundPlayed && _hitDepth == 0 && self.Fsm is { } fsm && Game.Client.HitBurst.Sends() &&
            (fsm.IsSubFsm || fsm.GameObject == HeroController.SilentInstance.gameObject)) {
            HeroHitBurst?.Invoke(Game.Client.HitBurst.Info(Game.Client.HitBurst.Kinds.Wound)!);
        }

        if (HeartGetUpPlayed == null || self.Fsm == null || self.State == null) return;
        if (!Game.Client.HeartGetUp.Sends(self.Fsm.GameObject != null ? self.Fsm.GameObject.name : null, self.Fsm.Name)) {
            return;
        }

        var info = Game.Client.HeartGetUp.Info(System.Array.IndexOf(self.Fsm.States, self.State),
            System.Array.IndexOf(self.State.Actions, self));
        if (info != null) HeartGetUpPlayed.Invoke(info);
    }

    /// <summary>(coop, 0.7.1) A copied swing never parries (DamageAnimationEffect), so each one here is this hero's.</summary>
    private static System.Collections.IEnumerator OnDamageHeroNailClash(
        Func<DamageHero, float, string, UnityEngine.Vector3, System.Collections.IEnumerator> orig, DamageHero self, float direction,
        string colliderTag, UnityEngine.Vector3 clasherPos) {
        if (HeroParried != null) {
            var needle = colliderTag == "Nail Attack";
            var at = self.transform.position;
            var hero = HeroController.instance;
            var (x, y) = Game.Client.NeedleParry.Flash(direction, hero ? hero.transform.localScale.x : 1f, needle);
            HeroParried.Invoke(Game.Client.NeedleParry.Info(
                at.x, at.y, clasherPos.x + x, clasherPos.y + y, needle && self.noClashFreeze));
        }

        return orig(self, direction, colliderTag, clasherPos);
    }

    private static void OnHeroAudioPlayFootstep(Action<HeroAudioController> orig, HeroAudioController self) {
        if (HeroFootstep == null) {
            orig(self);
            return;
        }

        // the game fires OnPlayFootstep only when the footstep plays (CanPlayFootsteps, not blocked)
        var played = false;
        void Mark() => played = true;
        self.OnPlayFootstep += Mark;
        try {
            orig(self);
        } finally {
            self.OnPlayFootstep -= Mark;
        }

        if (played) HeroFootstep.Invoke();
    }

    private static void OnGameMapPositionCompassAndCorpse(Action<GameMap> orig, GameMap self) {
        orig(self);

        GameMapPositionCompassAndCorpse?.Invoke(self);
    }

    private static void OnGameMapCloseQuickMap(Action<GameMap> orig, GameMap self) {
        orig(self);

        GameMapCloseQuickMap?.Invoke(self);
    }

    private static void OnToolItemManagerSetEquippedCrest(Action<string> orig, string crestId) {
        if (ToolItemManagerSetEquippedCrest == null) {
            orig(crestId);
            return;
        }

        ToolItemManagerSetEquippedCrest.Invoke(orig, crestId);
    }

    private static void OnCameraLockAreaAwake(Action<CameraLockArea> orig, CameraLockArea self) {
        orig(self);

        CameraLockAreaAwake?.Invoke(self);
    }
}
