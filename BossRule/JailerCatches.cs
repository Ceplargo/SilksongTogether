using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7.1 hits) A Slab Jailer's stomp catches any player it takes (JailerCatch). In a game that follows the room, his copy
/// has the stomp's Catch Collider and his whole Control, switched off. When that game's own hero enters the collider, the
/// copy's Control runs there from Catch Start to its end: the game's own steps, once, on the hero it caught (SSMP leaves
/// the room's clips and steps for that copy out meanwhile, TakeoverStates.RunsOwnCatch). The room is told, and the game
/// running it takes its Jailer through the same states with only the steps that show him on (JailerCatch.Shows), until the
/// caught player is gone; then he lands as from a stomp that caught nobody. If the copy goes mid-catch because this game
/// now runs the room, the original goes on from the copy's state.
/// </summary>
internal static class JailerCatches {
    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game runs the room; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private const string Jailer = "Slab Fly Large Cage", CopyMark = "(Clone)";

    private static string? _room;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;

    private static float _nextLook;
    private static PlayMakerFSM? _original, _copy;

    // this game's own hero, held by the copy
    private static PlayMakerFSM? _holding;
    private static string _state = "";
    private static float? _goneAt, _appliedAt;
    private static bool _refused, _broke;

    // another player's catch, shown by the original here
    private static readonly HashSet<string> Held = [];
    private static readonly List<FsmStateAction> SwitchedOff = [];
    private static readonly List<(FsmStateAction[] Steps, int At, FsmStateAction Own)> StoodIn = [];
    private static float _shownAt;
    private static bool _showing, _wasKinematic;

    /// <summary>The switch jailer_catch's twin turns off (a skipped bool method returns false): only the hero of the game
    /// that runs the room is caught.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Catches() => true;

    /// <summary>Every frame, out of a session too: a hero held as the connection went is still carried off or let go.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _room) {
            _room = scene;
            (_original, _copy, _holding, _goneAt, _appliedAt, _nextLook, _showing) = (null, null, null, null, null, 0f, false);
            Held.Clear();
            SwitchedOff.Clear();
            StoodIn.Clear();
        }

        if (!JailerCatch.HasCatch(scene)) return;
        if ((!_original || !_copy) && Time.unscaledTime >= _nextLook) {
            _nextLook = Time.unscaledTime + 0.5f;
            Look();
        }

        if (_holding is not null) Follow(scene!);
        if (_showing) Show();
    }

    /// <summary>His Control, the room's own and SSMP's copy's; the copy's Catch Collider then tells which hero it took.</summary>
    private static void Look() {
        foreach (var fsm in from i in Enumerable.Range(0, SceneManager.sceneCount)
                 let s = SceneManager.GetSceneAt(i)
                 where s.isLoaded && s.name != "DontDestroyOnLoad"
                 from root in s.GetRootGameObjects()
                 from f in root.GetComponentsInChildren<PlayMakerFSM>(true)
                 where f.name.StartsWith(Jailer, StringComparison.Ordinal) && f.FsmName == "Control"
                 select f) {
            if (!fsm.name.EndsWith(CopyMark, StringComparison.Ordinal)) {
                _original = fsm;
                continue;
            }

            _copy = fsm;
            if (Part(fsm, "Catch Collider") is { } box && !box.GetComponent<JailerBox>()) {
                box.AddComponent<JailerBox>().Control = fsm;
            }
        }
    }

    /// <summary>A body went into his copy's Catch Collider: this game's own hero is caught there and then, as Trigger2dEvent
    /// sends CATCH in the game running him.</summary>
    internal static void Entered(PlayMakerFSM copy, Collider2D other) {
        if (_holding is not null || _room == null || !other.CompareTag("HeroBox") ||
            HeroController.SilentInstance is not { } hero || !hero || !other.transform.IsChildOf(hero.transform) || !Catches()) return;
        var c = hero.cState;
        if (!JailerCatch.Takes(c.dead, c.hazardDeath, c.hazardRespawning, c.transitioning)) return;
        Debug.Log($"[BossRule] Jailer: his copy caught this game's hero at {hero.transform.position}, he at {copy.transform.position}, " +
                  $"the box {Part(copy, "Catch Collider")?.GetComponent<Collider2D>()?.bounds} ({_room})");
        (_holding, _state, _goneAt, _appliedAt, _refused, _broke) = (copy, JailerCatch.First, null, null, false, false);
        Tell(JailerCatch.Word.Caught);
        foreach (var step in copy.FsmStates.First(s => s.Name == "Catch Land").Actions.OfType<CallStaticMethod>()) {
            step.Enabled = false;  // the delivery break, for a catch that stands (JailerCatch.BreaksDeliveries)
        }

        foreach (var fsm in copy.GetComponents<PlayMakerFSM>()) {
            if (fsm.FsmName == "Take Silk") Run(fsm, fsm.Fsm.StartState);  // his Rune Flashing sends it TAKE SILK
        }

        Run(copy, JailerCatch.First);
    }

    /// <summary>Runs a copy's switched-off FSM from that state, entered once: its own start state is that one for now, as
    /// a first enable enters the start state.</summary>
    internal static void Run(PlayMakerFSM fsm, string state) {
        (fsm.Fsm.StartState, fsm.Fsm.RestartOnEnable) = (state, true);
        fsm.enabled = true;
        if (!fsm.Fsm.Started) fsm.Fsm.Start();
    }

    private static void Follow(string scene) {
        var hero = HeroController.SilentInstance;
        if (!hero) {
            _holding = null;  // quit to the menu: the hero went with its room
            return;
        }

        var runs = _holding && _holding!.isActiveAndEnabled;
        if (runs) (_state, _goneAt) = (_holding!.ActiveStateName, null);
        else _goneAt ??= Time.unscaledTime;
        switch (JailerCatch.Step(_state, _appliedAt != null, _refused, runs, _original && _original != _holding && _original!.isActiveAndEnabled,
                    runs ? 0f : Time.unscaledTime - _goneAt!.Value)) {
            case JailerCatch.Next.TakesOriginal:
                Debug.Log($"[BossRule] Jailer: his copy went in {_state}, the original goes on with this game's hero ({scene})");
                (_holding, _goneAt) = (_original, null);
                _original!.FsmVariables.FindFsmBool("Catching Hero").Value = true;
                _original.GetComponent<HealthManager>().IsInvincible = true;
                _original.SetState(_state);
                break;
            case JailerCatch.Next.Frees:
                Free(hero!, scene);
                break;
            case JailerCatch.Next.Ends when JailerCatch.SendsOn(GameManager.instance.IsInSceneTransition || hero!.cState.transitioning,
                Time.unscaledTime - _appliedAt!.Value):
                Debug.Log($"[BossRule] Jailer: the way to the Slab begun here, his last state's never came ({scene})");
                _appliedAt = Time.unscaledTime;
                GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo {
                    SceneName = "Slab_03", EntryGateName = "door_slabCaged", PreventCameraFadeOut = true,
                    WaitForSceneTransitionCameraFade = true
                });
                break;
            case JailerCatch.Next.Goes when !_broke && JailerCatch.BreaksDeliveries(_state):
                _broke = true;
                DeliveryQuestItem.BreakAll();
                break;
        }
    }

    /// <summary>Harmony postfix on HeroSlabCapture.ApplyCaptured, a static method with no caller to ask: the capture this
    /// game's catch gave.</summary>
    public static void AppliedPostfix() {
        if (_holding is null) return;
        _appliedAt = Time.unscaledTime;
        Debug.Log($"[BossRule] Jailer: this game's hero goes to the Slab ({_room})");
    }

    /// <summary>Lets this game's hero go as his own Uncatch does, with what the catch's states took.</summary>
    private static void Free(HeroController hero, string scene) {
        Debug.Log($"[BossRule] Jailer: this game's hero is let go, the catch stood in {_state}, refused {_refused} ({scene})");
        if (_holding && _holding!.name.EndsWith(CopyMark, StringComparison.Ordinal)) _holding.enabled = false;
        _holding = null;
        hero.GetComponent<MeshRenderer>().enabled = true;
        hero.cState.fakeHurt = false;
        hero.RegainControl();
        hero.StartAnimationControl();
        var pd = PlayerData.instance;
        (pd.disableSilkAbilities, pd.isInvincible, pd.disableInventory, pd.disableSaveQuit, pd.disablePause) =
            (false, false, false, false, false);
        StaticVariableList.SetValue("HeroInCage", false);
        FSMUtility.SendEventToGameObject(hero.gameObject, "FSM CANCEL");
        if (ScreenFaderUtils.IsInBlack) ScreenFaderUtils.Fade(Color.black, Color.clear, 0.3f);  // from Audio Cut on
        GameCameras.instance.HUDIn();  // the HUD, out from Capture Flash on
        Tell(JailerCatch.Word.Free);
    }

    private static void Tell(JailerCatch.Word word) {
        if (HeroHides.Username?.Invoke() is { Length: > 0 } name) Tell(name, word);
    }

    private static void Tell(string player, JailerCatch.Word word) {
        if (_room != null) Send?.Invoke(_room, JailerCatch.Prefix + JailerCatch.Text(player, word));
    }

    /// <summary>Another game in this room: its hero is caught or let go, or this game's catch is refused.</summary>
    public static void Echo(string text) {
        if (JailerCatch.Parse(text) is not var (player, word) || !Catches()) return;
        if (word == JailerCatch.Word.Refused) {
            if (player == HeroHides.Username?.Invoke()) _refused = true;
            return;
        }

        if (word == JailerCatch.Word.Free) {
            Left(player);
            return;
        }

        if (!_original) Look();
        var control = _original;
        var alive = control && control!.isActiveAndEnabled && !control.GetComponent<HealthManager>().isDead;
        var answer = JailerCatch.Hears(SceneHost?.Invoke() == true, alive, alive && JailerCatch.Holds(control!.ActiveStateName));
        Debug.Log($"[BossRule] Jailer: a catch of {player}, from {(control ? control!.ActiveStateName : "no Jailer")}: {answer}");
        if (answer == JailerCatch.Answer.Refuses) Tell(player, JailerCatch.Word.Refused);
        if (answer is JailerCatch.Answer.Shows or JailerCatch.Answer.Stands) Held.Add(player);
        if (answer != JailerCatch.Answer.Shows) return;
        var hero = HeroController.instance;
        foreach (var state in control!.FsmStates.Where(s => JailerCatch.Holds(s.Name))) {
            var steps = state.Actions;
            for (var i = 0; i < steps.Length; i++) {
                if (!steps[i].Enabled || Shows(steps[i], hero.gameObject)) continue;
                if (steps[i] is Tk2dPlayAnimationWithEvents && JailerCatch.HeroClip(state.Name) is { } clip) {
                    // the state lasts as long as the clip this game's hero does not play
                    StoodIn.Add((steps, i, steps[i]));
                    steps[i] = new Wait { time = hero.AnimCtrl.GetClip(clip)?.Duration ?? 0f, finishEvent = FsmEvent.Finished, realTime = false };
                    continue;
                }

                steps[i].Enabled = false;
                SwitchedOff.Add(steps[i]);
            }
        }

        _wasKinematic = control.GetComponent<Rigidbody2D>().isKinematic;
        _shownAt = Time.time;
        _showing = true;
        control.SetState(JailerCatch.First);
    }

    /// <summary>That player left this room or the game: the Jailer here holds it no more.</summary>
    public static void Left(string player) => Held.Remove(player);

    /// <summary>This game left the session: its Jailer holds nobody else's hero.</summary>
    public static void Alone() => Held.Clear();

    private static bool Shows(FsmStateAction action, GameObject hero) {
        var target = action.GetType().GetField("gameObject", BindingFlags.Public | BindingFlags.Instance)?.GetValue(action)
            is FsmOwnerDefault owner ? action.Fsm.GetOwnerDefaultTarget(owner) : null;
        return JailerCatch.Shows(action.GetType().Name, target == hero, target ? target!.name : null,
            action is DoCameraShake { VisibleRenderer: { } seen } && action.Fsm.GetOwnerDefaultTarget(seen));
    }

    /// <summary>Every frame of a shown catch: out of it, once its players are gone.</summary>
    private static void Show() {
        var control = _original;
        if (!control || !control!.isActiveAndEnabled) {  // this game's room went on without him
            EndShow();
            return;
        }

        var now = control.ActiveStateName;
        if (!JailerCatch.Holds(now)) {
            EndShow();
            return;
        }

        if (JailerCatch.LetsGoNow(Held.Count, Time.time - _shownAt)) {
            Debug.Log($"[BossRule] Jailer: lets go of the shown catch in {now}, {Time.time - _shownAt:0.0} s");
            EndShow();
            foreach (var part in JailerCatch.Parts) Part(control, part)?.SetActive(false);
            control.GetComponent<Rigidbody2D>().isKinematic = _wasKinematic;
            var health = control.GetComponent<HealthManager>();
            (health.IsInvincible, health.InvincibleFromDirection) = (false, 0);
            control.SetState(JailerCatch.LetsGo);
        }
    }

    private static void EndShow() {
        foreach (var action in SwitchedOff) action.Enabled = true;
        SwitchedOff.Clear();
        foreach (var (steps, at, own) in StoodIn) steps[at] = own;
        StoodIn.Clear();
        Held.Clear();
        _showing = false;
    }

    private static GameObject? Part(PlayMakerFSM control, string variable) =>
        control.FsmVariables.FindFsmGameObject(variable)?.Value is { } part && part ? part : null;
}

/// <summary>On a Jailer copy's Catch Collider: tells JailerCatches what enters it.</summary>
internal class JailerBox : MonoBehaviour {
    public PlayMakerFSM? Control;

    private void OnTriggerEnter2D(Collider2D other) {
        if (Control) JailerCatches.Entered(Control!, other);
    }
}
