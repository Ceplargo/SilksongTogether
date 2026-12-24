using System;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 hits, NOTES 2990) The Cogwork Dancers' arena in the other games goes by the room's game. It is no entity, so
/// each game's own arena beat on its own timer, which swings the pendulum and starts each phase's music
/// (<see cref="DanceBeatComponent"/>), and showed a combo's ring at its own combos: that comes with the dancers' state.
/// </summary>
internal static class DanceArena {
    private static readonly HarmonyLib.AccessTools.FieldRef<Wait, float> Timer =
        HarmonyLib.AccessTools.FieldRefAccess<Wait, float>("timer");

    /// <summary>The room's number for this run of dives, by which their voices are picked; none outside the fight.</summary>
    public static byte? Seed;

    /// <summary>When the ring last came: both dancers bring the same one.</summary>
    private static float _ringAt = float.MinValue;

    /// <summary>A copied dancer's state, as the scene host sent it (original: this game's hidden one).</summary>
    public static void OnState(GameObject? original, GameObject? copy, string? before, string state) {
        if (original == null || original.transform.parent is not { } arena) return;
        if (original.scene.name != DanceDives.Scene) {
            if (DanceDives.RingsIn(original.scene.name)) Combo(arena, before, state); // (0.7.1 sounds B) the Clover arena's
            return;
        }

        // a dash's dust ends with the dash: the action that ends it acts only as its state is left, so no copy of it comes
        if (before == DanceDives.Dash && before != state && copy != null && DanceDives.EndsDust() &&
            copy.transform.Find("Pt Dash") is { } dust && dust.TryGetComponent<ParticleSystem>(out var particles)) {
            particles.Stop();
        }

        if (state == "Death Steam" && before != state && copy != null && HitPieces.Alike()) ChunksAt(arena, copy.transform.position);
        Combo(arena, before, state);
    }

    /// <summary>The ring comes as the first dancer enters its combo, and goes as one leaves it.</summary>
    private static void Combo(Transform arena, string? before, string state) {
        if (state == DanceDives.Combo && before != state && Time.unscaledTime - _ringAt > 0.5f) {
            _ringAt = Time.unscaledTime;
            Ring(arena, true);
        } else if (before == DanceDives.Combo && before != state) {
            Ring(arena, false);
        }
    }

    /// <summary>
    /// (NOTES 2993) A dancer dies: its chunks wait where it stands. The arena puts them at the dancer its own FSM named,
    /// which here it never did, and they flew from the arena's middle. They are named as that dancer, so it leaves them.
    /// </summary>
    private static void ChunksAt(Transform arena, Vector3 at) {
        if (FsmOf(arena, "Control") is not { } control) return;
        foreach (var name in new[] { "Death Chunks 2", "Death Chunks 1" }) {
            if (arena.Find(name) is not { } chunks || chunks.gameObject.activeSelf) continue;
            chunks.position = new Vector3(at.x, at.y, chunks.position.z);
            control.FsmVariables.GetFsmGameObject("Stunned Dancer").Value = chunks.gameObject; // the next one out, last
        }
    }

    /// <summary>The arena's own actions for the ring, its glow and its sound, held off in this game (StagePicks): run as
    /// its state would on its way in and out.</summary>
    private static void Ring(Transform arena, bool comes) {
        if (FsmOf(arena, "Control") is not { } control) return;
        foreach (var action in control.Fsm.GetState(DanceDives.Combo)?.Actions ?? []) {
            if (action.Enabled || !StagePicks.Holds(DanceDives.Combo, action.GetType().Name, DanceDives.Arena)) continue;
            if (comes) action.OnEnter();
            else action.OnExit();
        }
    }

    /// <summary>The arena's beat timer, while it runs (its Beat Control's Pause).</summary>
    private static Wait? Pause(Transform arena) =>
        FsmOf(arena, "Beat Control") is { ActiveStateName: "Pause" } beat
            ? Array.Find(beat.Fsm.ActiveState.Actions, a => a is Wait) as Wait
            : null;

    /// <summary>How long the arena's beat timer has waited, if it runs.</summary>
    public static float? Waited(Transform arena) => Pause(arena) is { } wait ? Timer(wait) : null;

    /// <summary>That timer set to have waited so long.</summary>
    public static void Wait(Transform arena, float waited) {
        if (Pause(arena) is { } wait) Timer(wait) = waited;
    }

    private static PlayMakerFSM? PendulumOf() {
        if (_pendulum == null && UnityEngine.GameObject.Find("Boss Scene/pendulum_pivot") is { } pivot) {
            _pendulum = FsmOf(pivot.transform, "Control");
        }

        return _pendulum;
    }

    private static PlayMakerFSM? _pendulum;

    /// <summary>The number of the state the pendulum is in (255: not found).</summary>
    public static byte Pendulum() => Number(PendulumOf());

    /// <summary>The number of the state the arena's music is in: which phase it started last, if it still plays.</summary>
    public static byte Music(Transform arena) => Number(FsmOf(arena, "Music Control"));

    private static byte Number(PlayMakerFSM? fsm) =>
        fsm != null ? (byte) Array.IndexOf(fsm.FsmStates, fsm.Fsm.ActiveState) : byte.MaxValue;

    private static string Named(PlayMakerFSM? fsm, byte state) =>
        fsm != null && state < fsm.FsmStates.Length ? fsm.FsmStates[state].Name : "";

    /// <summary>Whether the room's arena, its music in that state, has started a phase this one has not.</summary>
    public static bool Starts(Transform arena, byte room) =>
        FsmOf(arena, "Music Control") is { } music && DanceDives.Starts(music.ActiveStateName, Named(music, room));

    /// <summary>The phase the room's arena has started starts here too, once this one waits for it: false until then.</summary>
    public static bool Start(Transform arena) {
        if (FsmOf(arena, "Control") is not { } control || !DanceDives.Waits(control.ActiveStateName)) return false;
        control.SendEvent("BEAT");
        return true;
    }

    /// <summary>Whether a dive is out.</summary>
    public static bool Dives(Transform arena) {
        foreach (var pattern in DanceDives.Patterns) {
            if (arena.Find(pattern) is not { } dives) continue;
            foreach (Transform dive in dives) {
                if (dive.gameObject.activeInHierarchy && DanceDives.IsDive(dive.name)) return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The room's beat: this game beats now, unless its own timer already had this one, and its timer then waits two beats,
    /// so it beats alone only if the room's word stops (its player leaves). The word is the arena's own event, sent as its
    /// Beat state sends it. False when no beat runs here.
    /// </summary>
    public static bool Beat(Transform arena, byte room, float since) {
        if (Pause(arena) is not { } wait) return false;
        var pendulum = PendulumOf();
        var swing = Named(pendulum, room);
        if (!DanceDives.HadBeat(pendulum != null ? pendulum.ActiveStateName : "", swing, since, wait.time.Value)) {
            var control = FsmOf(arena, "Control");
            // a phase's first beat is the room's to say (Start)
            if (control != null && !DanceDives.Waits(control.ActiveStateName)) control.SendEvent("BEAT");

            EventRegister.SendEvent("BEAT", arena.gameObject);
        }

        if (pendulum != null) {
            for (var i = 0; i < 8; i++) { // at most once round, the rest included
                var own = pendulum.ActiveStateName;
                if ((DanceDives.Rest(own, swing) ?? (DanceDives.Behind(own, swing) > 0 ? "BEAT" : null)) is not { } word) break;
                pendulum.SendEvent(word);
            }
        }

        Timer(wait) = -wait.time.Value;
        return true;
    }

    private static PlayMakerFSM? FsmOf(Transform of, string name) =>
        Array.Find(of.GetComponents<PlayMakerFSM>(), f => f.FsmName == name);
}
