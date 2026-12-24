using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.LowLevel;

namespace SSMP.Util;

/// <summary>
/// MonoBehaviour that offers static utilities methods.
/// </summary>
internal class MonoBehaviourUtil : MonoBehaviour {
    /// <summary>
    /// The instance of this class.
    /// </summary>
    public static MonoBehaviourUtil Instance = null!;

    /// <summary>
    /// Event that is execute each Unity update tick.
    /// </summary>
    public event Action? OnUpdateEvent;

    /// <summary>
    /// Event that is executed each Unity late update tick, after every update (the game's FSMs included).
    /// </summary>
    public event Action? OnLateUpdateEvent;

    /// <summary>
    /// (coop) Event that is executed each physics step (a long frame runs several before that frame's updates).
    /// </summary>
    public event Action? OnFixedUpdateEvent;

    // (coop, optimization fix D) each event's handlers, read again only when one is added or removed
    private readonly HandlerList _updateHandlers = new(), _fixedUpdateHandlers = new(), _lateUpdateHandlers = new();

    public void Awake() {
        if (Instance != null) {
            Destroy(this);
            return;
        }

        Instance = this;
        _mainThreadId = Environment.CurrentManagedThreadId;
        _frameEnds = InsertFrameEnd();
    }

    private static int _mainThreadId = -1;
    private static bool _frameEnds;
    private static int _lastFrameEnd = -1;

    /// <summary>(coop, 0.7.1) Whether a call on this thread is gathered for <see cref="OnFrameEnd"/>: the game's own
    /// thread, while the frame's end runs each frame (if another mod's player loop drops it, nothing is gathered).
    /// </summary>
    public static bool GathersFrame => _frameEnds && Environment.CurrentManagedThreadId == _mainThreadId &&
                                       Time.frameCount - _lastFrameEnd <= 1;

    /// <summary>
    /// (coop, 0.7.1) Event that is executed once a frame after every script's LateUpdate (the first step of the
    /// player loop's PostLateUpdate): the client's update manager hands that frame's entity data over at once there
    /// (FrameSends).
    /// </summary>
    public static event Action? OnFrameEnd;

    /// <summary>(coop, 0.7.1 hits) The same step, just before <see cref="OnFrameEnd"/>: a last send still goes with the
    /// frame's data. An animator's LateUpdate may start a state after <see cref="OnLateUpdateEvent"/> ran.</summary>
    public static event Action? OnFrameEnding;

    /// <summary>(coop, 0.7.1) The player loop step that runs <see cref="OnFrameEnd"/>.</summary>
    private struct FrameEndStep {
    }

    private static bool InsertFrameEnd() {
        var root = PlayerLoop.GetCurrentPlayerLoop();
        var systems = root.subSystemList;
        for (var i = 0; i < systems.Length; i++) {
            if (systems[i].type != typeof(UnityEngine.PlayerLoop.PostLateUpdate)) {
                continue;
            }

            var steps = systems[i].subSystemList ?? [];
            var withEnd = new PlayerLoopSystem[steps.Length + 1];
            withEnd[0] = new PlayerLoopSystem { type = typeof(FrameEndStep), updateDelegate = RunFrameEnd };
            Array.Copy(steps, 0, withEnd, 1, steps.Length);
            systems[i].subSystemList = withEnd;
            root.subSystemList = systems;
            PlayerLoop.SetPlayerLoop(root);
            _lastFrameEnd = Time.frameCount;
            return true;
        }

        Debug.LogWarning("SSMP: no PostLateUpdate in the player loop; entity data is sent as it comes");
        return false;
    }

    private static void RunFrameEnd() {
        _lastFrameEnd = Time.frameCount;
        try {
            OnFrameEnding?.Invoke();
        } catch (Exception e) {
            Debug.LogException(e);
        }

        try {
            OnFrameEnd?.Invoke();
        } catch (Exception e) {
            Debug.LogException(e);
        }
    }

    public void Update() {
        if (OnUpdateEvent == null) {
            return;
        }

        // Each handler on its own: a handler that throws would otherwise skip every handler after it that frame, and
        // entity sync shares this event with save sync (a save item that threw every frame froze enemy movement)
        foreach (var handler in _updateHandlers.Of(OnUpdateEvent)) {
            try {
                ((Action) handler)();
            } catch (Exception e) {
                Debug.LogException(e);
            }
        }
    }

    public void FixedUpdate() {
        if (OnFixedUpdateEvent == null) {
            return;
        }

        foreach (var handler in _fixedUpdateHandlers.Of(OnFixedUpdateEvent)) {
            try {
                ((Action) handler)();
            } catch (Exception e) {
                Debug.LogException(e);
            }
        }
    }

    public void LateUpdate() {
        if (OnLateUpdateEvent == null) {
            return;
        }

        foreach (var handler in _lateUpdateHandlers.Of(OnLateUpdateEvent)) {
            try {
                ((Action) handler)();
            } catch (Exception e) {
                Debug.LogException(e);
            }
        }
    }

    /// <summary>
    /// Destroys all children of a given GameObject.
    /// </summary>
    /// <param name="gameObject">The GameObject to destroy all children of.</param>
    public static void DestroyAllChildren(GameObject gameObject) {
        DestroyAllChildren(gameObject, new List<string>());
    }

    /// <summary>
    /// Destroys all children of the given GameObject, excluding game objects that match the names in the
    /// given list.
    /// </summary>
    /// <param name="gameObject">The GameObject to destroy all children of.</param>
    /// <param name="exclude">The list of names to exclude.</param>
    public static void DestroyAllChildren(
        GameObject gameObject,
        List<string> exclude
    ) {
        for (var i = 0; i < gameObject.transform.childCount; i++) {
            var child = gameObject.transform.GetChild(i);

            if (exclude.Contains(child.name)) {
                continue;
            }

            Destroy(child.gameObject);
        }
    }
}
