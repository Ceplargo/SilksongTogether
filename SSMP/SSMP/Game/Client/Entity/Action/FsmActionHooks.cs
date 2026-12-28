using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using SSMP.Logging;
using UnityEngine.SceneManagement;
// ReSharper disable ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

namespace SSMP.Game.Client.Entity.Action; 

/// <summary>
/// Static class for registering callbacks on the "OnEnter" method of an <see cref="FsmStateAction"/> class.
/// </summary>
internal static class FsmActionHooks {
    /// <summary>
    /// Dictionary mapping types (subtypes of <see cref="FsmStateAction"/>) to an hook class.
    /// </summary>
    private static readonly Dictionary<Type, FsmActionHook> TypeEvents;

    /// <summary>
    /// List of all registered hooks. Used to loop over and remove all.
    /// </summary>
    // ReSharper disable once CollectionNeverQueried.Local
    private static readonly List<Hook> Hooks;

    /// <summary>
    /// The classes whose own "OnEnter" is hooked. A type that inherits its "OnEnter" shares that hook: a second hook on
    /// it would call every callback of those types twice (PlayAudioEvent and PlayAudioEventRandom both run
    /// PlayAudioEventBase's, so each was sent twice and the second copy of a random sound picked its own clip).
    /// </summary>
    private static readonly HashSet<Type> HookedOnEnters;

    /// <summary>
    /// (coop) Each action without an "OnEnter" of its own: the start time of the state entry its "OnUpdate" last told.
    /// </summary>
    private static readonly ConditionalWeakTable<FsmStateAction, StrongBox<float>> UpdatedEntries = new();

    static FsmActionHooks() {
        TypeEvents = new Dictionary<Type, FsmActionHook>();
        Hooks = new List<Hook>();
        HookedOnEnters = new HashSet<Type>();
    }

    /// <summary>
    /// Register hooks for the FSM actions.
    /// </summary>
    public static void RegisterHooks() {
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    /// <summary>
    /// Deregister hooks for the FSM actions. This will also clear the registered hooks for the type events.
    /// </summary>
    public static void DeregisterHooks() {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        
        ResetHooks();
    }

    /// <summary>
    /// Register an action as callback on the "OnEnter" method of an <see cref="FsmStateAction"/> class.
    /// </summary>
    /// <param name="type">The subtype of <see cref="FsmStateAction"/> to register the callback for.</param>
    /// <param name="action">The action that will be called when the "OnEnter" method executes with the instance
    /// as the parameter to the action.</param>
    public static void RegisterFsmStateActionType(Type type, Action<FsmStateAction> action) {
        if (!TypeEvents.TryGetValue(type, out var fsmActionHook)) {
            fsmActionHook = new FsmActionHook();

            var onEnterMethodInfo = ActionEntry.Of(type);

            if (onEnterMethodInfo.Name != "OnEnter") {
                // (coop, 0.7.3) its "OnEnter" is shared with other component types (ActionEntry)
                if (HookedOnEnters.Add(onEnterMethodInfo.DeclaringType!)) {
                    Hooks.Add(new Hook(onEnterMethodInfo, OnActionDone));
                }
            } else if (onEnterMethodInfo.DeclaringType == typeof(FsmStateAction)) {
                // (coop) FsmStateAction's own empty "OnEnter" is every such action's (SpawnObjectFromGlobalPoolOverTimeV2,
                // the Rock Roller's trail of pops, has none), so its "OnUpdate" tells each state entry once instead
                Hooks.Add(new Hook(type.GetMethod("OnUpdate")!, OnActionUpdated));
            } else if (HookedOnEnters.Add(onEnterMethodInfo.DeclaringType!)) {
                Hooks.Add(new Hook(
                    onEnterMethodInfo,
                    OnActionEntered
                ));
            }

            TypeEvents.Add(type, fsmActionHook);
        }

        fsmActionHook.HookEvent += action;
    }

    /// <summary>
    /// Callback method on the "OnEnter" method for a specific <see cref="FsmStateAction"/> class.
    /// </summary>
    /// <param name="orig">The original method.</param>
    /// <param name="self">The instance on which it was called.</param>
    private static void OnActionEntered(Action<FsmStateAction> orig, FsmStateAction self) {
        // (coop, 0.7 hits) whether a switch-on's object was on before it ran (SwitchSkip: the scene host's came on fresh or found it on)
        if (self is HutongGames.PlayMaker.Actions.ActivateGameObject activation) EntityFsmActions.NoteWasOn(activation);
        orig(self);
        
        if (!TypeEvents.TryGetValue(self.GetType(), out var fsmActionHook)) {
            Logger.Warn("Hook was fired but no associated hook class was found");
            return;
        }

        fsmActionHook.InvokeEvent(self);
    }

    /// <summary>
    /// (coop, 0.7.3) Callback method on the "DoAction" method of an action whose "OnEnter" other types share (ActionEntry).
    /// </summary>
    private static void OnActionDone(Action<FsmStateAction, UnityEngine.Component> orig, FsmStateAction self, UnityEngine.Component component) {
        orig(self, component);
        Tell(self);
    }

    /// <summary>
    /// (coop) Callback method on the "OnUpdate" method of an action without an "OnEnter" of its own: its type's callbacks
    /// on the first update of each entry of its state (the state's start time is new), before the update itself.
    /// </summary>
    private static void OnActionUpdated(Action<FsmStateAction> orig, FsmStateAction self) {
        var entered = self.State?.RealStartTime;
        var told = UpdatedEntries.GetValue(self, _ => new StrongBox<float>(float.NaN));
        if (entered.HasValue && !told.Value.Equals(entered.Value)) {
            told.Value = entered.Value;
            if (TypeEvents.TryGetValue(self.GetType(), out var fsmActionHook)) {
                fsmActionHook.InvokeEvent(self);
            }
        }

        orig(self);
    }

    /// <summary>
    /// (coop, 0.7 sounds A) An action's callbacks outside its OnEnter: a FaceObject's turn, which can come in its
    /// OnUpdate (EntityFsmActions.Turns). Nothing for a type no entity registered.
    /// </summary>
    public static void Tell(FsmStateAction action) {
        if (TypeEvents.TryGetValue(action.GetType(), out var fsmActionHook)) {
            fsmActionHook.InvokeEvent(action);
        }
    }

    /// <summary>
    /// Callback method for when the scene changes, used to reset all hooks.
    /// </summary>
    private static void OnSceneChanged(Scene oldScene, Scene newScene) {
        ResetHooks();
    }

    /// <summary>
    /// Reset all hooks for the type events.
    /// </summary>
    private static void ResetHooks() {
        foreach (var actionHook in TypeEvents.Values) {
            actionHook.Clear();
        }
    }

    /// <summary>
    /// A wrapper class containing an event for all callbacks of a hook.
    /// </summary>
    private class FsmActionHook {
        /// <summary>
        /// Event for the callbacks on the hook.
        /// </summary>
        public event Action<FsmStateAction> HookEvent;

        /// <summary>
        /// Invokes all (if any) callbacks to this hook.
        /// </summary>
        /// <param name="fsmStateAction">The instance on which the hook triggered.</param>
        public void InvokeEvent(FsmStateAction fsmStateAction) {
            HookEvent?.Invoke(fsmStateAction);
        }

        /// <summary>
        /// Clear all subscriptions to the hook event.
        /// </summary>
        public void Clear() {
            HookEvent = null;
        }
    }
}
