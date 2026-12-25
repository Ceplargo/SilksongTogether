using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.2) A boss room whose area is a box (BossArea.Box) shuts each gate only once this game's own hero is past it. In
/// some of them the gates shut before the fight's held start (the Bell Beast lands, the Clover Dancers' prince ends his
/// talk), and a friend who comes in mid-fight has the gates shut as its room loads: with the hero outside, both left it
/// standing at the door. The close is kept and sent as the hero walks in; an opening gate forgets it.
/// </summary>
internal static class BossGates {
    private static readonly List<(PlayMakerFSM Gate, string Close)> Held = [];
    private static BossArea? _area;
    private static bool _letting;

    /// <summary>The switch bellbeast_join's door twin skips (false: a gate shuts in front of a hero outside).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsForHero() => true;

    /// <summary>A room starts (or this game joined in it) with these bosses still to beat; none: nothing is held.</summary>
    public static void Room(IEnumerable<BossEntry>? entries) {
        Held.Clear();
        _area = entries?.FirstOrDefault(e => e.Area.Kind == "box")?.Area;
    }

    /// <summary>Prefix on <c>Fsm.ProcessEvent(FsmEvent, FsmEventData)</c>: keep a gate's close back.</summary>
    public static bool ProcessEventPrefix(Fsm __instance, FsmEvent fsmEvent) {
        if (_area == null || _letting || fsmEvent == null) return true;
        if (Held.Count > 0 && fsmEvent.Name is "BG OPEN" or "BG QUICK OPEN" or "OPEN") {
            Held.RemoveAll(h => !h.Gate || h.Gate.Fsm == __instance);
            return true;
        }

        if (HeroController.SilentInstance is not { } hero) return true;
        var at = hero.transform.position;
        if (!_area.GateWaits(fsmEvent.Name, at.x, at.y) || __instance.Owner is not PlayMakerFSM gate ||
            __instance.ActiveState?.Transitions.Any(t => t.EventName == fsmEvent.Name) != true || !WaitsForHero()) {
            return true;
        }

        if (Held.All(h => h.Gate != gate)) Held.Add((gate, fsmEvent.Name));
        Debug.Log($"[BossRule] The gate {gate.name} waits, open, for this game's hero ({Time.unscaledTime:F3})");
        return false;
    }

    /// <summary>Once per frame: the gates kept open shut as this game's hero walks in.</summary>
    public static void Tick() {
        if (Held.Count == 0 || _area == null || HeroController.SilentInstance is not { } hero) return;
        var at = hero.transform.position;
        if (!_area.BoxHolds(at.x, at.y)) return;
        Debug.Log($"[BossRule] This game's hero walked in: {Held.Count} gates shut ({Time.unscaledTime:F3})");
        _letting = true;
        try {
            foreach (var (gate, close) in Held.Where(h => h.Gate)) gate.SendEvent(close);
        } finally {
            _letting = false;
            Held.Clear();
        }
    }
}
