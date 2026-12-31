using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using MonoMod.RuntimeDetour;
using SSMP.Game.Server.Save;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.7.4) An enemy's death is one kill in the shared journal, however many players had hit it. The game counts a
/// kill in each game whose own player hit the enemy, and the enemy dies in every game of the room. Now each of them sends
/// its kill with that death's marker (ActionClaims.Kill), alone, and the server keeps the first and takes the others back
/// (decision "The lock"). Every player who hit still gets the journal's message. The game writes the kill inside the
/// enemy's own Die, so the death is known only for that call and can't be left over for a later one; a kill that a script
/// writes on its own goes unmarked, as before.
/// </summary>
internal static class JournalKills {
    /// <summary>The kills' item container.</summary>
    public const string Container = "EnemyJournalKillData";

    private static Hook? _recordHook;

    /// <summary>The enemy whose Die runs now, and its death's number.</summary>
    private static (GameObject Enemy, uint Death)? _dying;

    public static void Register() {
        try {
            _recordHook ??= new Hook(
                typeof(EnemyDeathEffects).GetMethod(nameof(EnemyDeathEffects.RecordKillForJournal),
                    BindingFlags.Public | BindingFlags.Instance)!, RecordKillForJournal
            );
        } catch (Exception e) {
            Logger.Error($"Could not hook the journal's kills, each player's counts as before:\n{e}");
        }
    }

    public static void Deregister() {
        _recordHook?.Dispose();
        _recordHook = null;
    }

    /// <summary>A number for a death of an enemy this game runs. Not Unity's Random: the game's own draws use that.</summary>
    public static uint NewDeath() => (uint) Guid.NewGuid().GetHashCode();

    /// <summary>Run an enemy's Die, or its copy's, as that death.</summary>
    public static void During(GameObject enemy, uint death, Action die) {
        var outer = _dying; // a boss's death can kill its summons
        _dying = (enemy, death);
        try {
            die();
        } finally {
            _dying = outer;
        }
    }

    /// <summary>Whether a death counts once. Not inlined: journal_once's twin skips it in both games.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CountsOnce() => true;

    private static void RecordKillForJournal(Action<EnemyDeathEffects> orig, EnemyDeathEffects self) {
        if (_dying is not { } dying || dying.Enemy != self.gameObject || !CountsOnce()) {
            orig(self);
            return;
        }

        ClaimHooks.Alone(Container, ActionClaims.Kill(dying.Death), () => orig(self));
    }
}
