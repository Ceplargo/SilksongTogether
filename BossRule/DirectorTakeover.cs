using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (coop, 0.7 sounds A, NOTES 2028) The Conchflies' director held at a takeover (<see cref="DirectorRule"/>): when this
/// game becomes the room's scene host after following it, and the room's Boss Scene has its fight on and its Boss AI
/// asleep or in its Start Pause, that Start Pause goes to Wait For Ready instead of on to Double V.
/// </summary>
internal static class DirectorTakeover {
    private static string? _room;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;

    private static bool _followed;
    private static PlayMakerFSM? _armed;

    /// <summary>Whether the armed director is held. Not inlined: director_takeover's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsNewDirector() => true;

    /// <summary>Once per frame, from the client add-on.</summary>
    public static void Tick() {
        var room = GameManager.SilentInstance?.sceneName;
        if (room != _room) {
            _room = room;
            _followed = false;
            _armed = null;
        }
        if (room == null) return;
        if (ArenaWins.NotSceneHost?.Invoke() == true) {
            _followed = true;
            _armed = null;
            return;
        }
        if (ArenaWins.SceneHost?.Invoke() != true) return;
        if (_followed) {
            _followed = false;
            _armed = Arm();
        }
        if (_armed == null) return;
        var state = _armed.ActiveStateName;
        if (state == DirectorRule.Asleep) return;
        if (DirectorRule.Held(state) is { } to && HoldsNewDirector()) {
            Debug.Log($"[BossRule] Took over {room}'s fight: its {DirectorRule.Fsm} started over in {state}, " +
                      $"held in {to} until both Drillers are ready; {Readies(_armed)}");
            _armed.SetState(to);
        }
        _armed = null;
    }

    /// <summary>
    /// Each Driller's Control state and Ready (under the director's Boss Scene) at the hold, read only: Wait For Ready
    /// goes on in this frame when both are True, so a True on a Driller mid-move would show here (NOTES 1995: a
    /// suspected stale Ready, unproven). One not active (a late load, its copy still standing in) is named as such.
    /// </summary>
    private static string Readies(PlayMakerFSM director) {
        var shown = new System.Collections.Generic.List<string>();
        foreach (var fsm in director.GetComponentsInChildren<PlayMakerFSM>(true)) {
            if (fsm == director || fsm.FsmName != DirectorRule.Control) continue;
            var ready = fsm.FsmVariables.FindFsmBool("Ready");
            if (ready == null) continue;
            shown.Add(fsm.gameObject.activeInHierarchy ? $"{fsm.gameObject.name} in {fsm.ActiveStateName}, Ready {ready.Value}"
                : $"{fsm.gameObject.name} not active, Ready {ready.Value}");
        }
        return shown.Count > 0 ? "its Drillers: " + string.Join("; ", shown) : "no Driller found";
    }

    /// <summary>The room's director that this takeover holds, or null (once per takeover: one search of the room).</summary>
    private static PlayMakerFSM? Arm() {
        foreach (var fsm in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) {
            if (fsm.FsmName != DirectorRule.Fsm || fsm.gameObject.name != DirectorRule.Object) continue;
            var control = fsm.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == DirectorRule.Control);
            if (!DirectorRule.Arms(control?.ActiveStateName, fsm.ActiveStateName) ||
                fsm.Fsm.States.All(s => s.Name != DirectorRule.To)) {
                // a takeover's director left as it was, and why (once per takeover)
                Debug.Log($"[BossRule] Took over {_room}: its {DirectorRule.Fsm} not held (Control {control?.ActiveStateName}, " +
                          $"{DirectorRule.Fsm} {fsm.ActiveStateName})");
                continue;
            }
            Debug.Log($"[BossRule] Took over {_room}'s fight with its {DirectorRule.Fsm} asleep: its start-over is held");
            return fsm;
        }
        return null;
    }
}
