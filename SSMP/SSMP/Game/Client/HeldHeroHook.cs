using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 looks, C10) The sender of <see cref="HeldHero"/>, apart from EntityFsmActions: that class takes every static
/// method of two parameters whose second is an FSM action for its network data methods.
/// </summary>
internal static class HeldHeroHook {
    /// <summary>(coop, 0.7 looks, C10) The hook that sees an attack's held-hero child turned on (HeldHero).</summary>
    // ReSharper disable once NotAccessedField.Local
    private static Hook? _hook;

    /// <summary>
    /// Hooks ActivateGameObject.OnEnter; from EntityFsmActions' static constructor. A hook that fails (a game update renamed the method)
    /// is logged, and a held hero shows in its own game only, as before.
    /// </summary>
    public static void Hook() {
        try {
            _hook = new Hook(
                typeof(ActivateGameObject).GetMethod(nameof(ActivateGameObject.OnEnter))!, ActivateHeldHero
            );
        } catch (System.Exception e) {
            Logger.Error($"Could not hook ActivateGameObject.OnEnter, a held hero is not sent:\n{e}");
        }
    }

    /// <summary>
    /// A Multihit FSM's state turned its held-hero child on (Lace's Cross Slash's Register Hit): its MULTIHIT came from
    /// its Multihitter catching this game's own hero (the other game's copy catches no player's copy), so this game's
    /// hero is held there; the attack object's name told to HeldHero.
    /// </summary>
    private static void ActivateHeldHero(System.Action<ActivateGameObject> orig, ActivateGameObject self) {
        var held = self.Fsm?.Name == "Multihit" && self.activate.Value ? self.Fsm.GetOwnerDefaultTarget(self.gameObject) : null;
        var wasOn = held == null || held.name != HeldHero.Child || held.activeSelf;
        orig(self);
        if (!wasOn && held!.activeSelf && held.transform.parent is { } attack) {
            HeldHero.Held(attack.name);
        }
    }
}
