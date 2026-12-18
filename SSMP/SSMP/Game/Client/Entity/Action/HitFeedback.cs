using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// A hit hero's own feedback (0.7 looks, C8; the project's ruling 2026-12-06: the other player's camera doesn't
/// shake for someone else's hit). The flash and shakes of a state that hurts this game's hero itself stay in this game:
/// the scene host's game doesn't send them to the copies. The Phantom's Stab End, whose DamageHeroDirectly hurts the
/// hero in the same state. Not the Phantom's Dragoon Down: her dive landing flashes whether or not it hits. Lace's Cross
/// Slash's Register Hit is never sent at all: its Multihit FSM is not one SSMP sends (the hit_feedback twin's runs).
/// </summary>
internal static class HitFeedback {
    /// <summary>The action type that hurts this game's hero from the state it runs in.</summary>
    public const string HurtsHero = "DamageHeroDirectly";

    /// <summary>
    /// Whether an action in a state with these actions (type name, enabled) is this game's hero's own hit feedback: the
    /// state hurts the hero itself.
    /// </summary>
    public static bool IsOwn(IEnumerable<(string Type, bool Enabled)> stateActions) =>
        stateActions.Any(a => a.Enabled && a.Type == HurtsHero);
}
