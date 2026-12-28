using System;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>(coop, 0.7.3) Gives those particle systems their seed as they start (<see cref="BulletSeeds"/>).</summary>
internal static class BulletVolleys {
    private static readonly System.Random Draws = new();
    private static readonly ConditionalWeakTable<PlayParticleEmitterChildren, StrongBox<int>> Last = new();
    private static Hook? _hook;

    /// <summary>Before that action plays them, in every game; at the first enemy of a session that needs it.</summary>
    public static void Hooks() =>
        _hook ??= new Hook(typeof(PlayParticleEmitterChildren).GetMethod(nameof(PlayParticleEmitterChildren.OnEnter))!, OnEnter);

    private static void OnEnter(Action<PlayParticleEmitterChildren> orig, PlayParticleEmitterChildren self) {
        var of = self.gameObject == null ? null : self.Fsm.GetOwnerDefaultTarget(self.gameObject);
        if (of != null && BulletSeeds.Alike()) {
            var at = of.transform.position;
            var seed = BulletSeeds.Of(of.name, at.x, at.y, Draws.Next);
            if (seed != 0) {
                Give(of, seed);
                Last.GetOrCreateValue(self).Value = seed;
            }
        }

        orig(self);
    }

    /// <summary>The seed that action's last volley took here, for the other games; 0 for none.</summary>
    public static int SeedOf(PlayParticleEmitterChildren action) => Last.TryGetValue(action, out var seed) ? seed.Value : 0;

    /// <summary>That seed to each particle system under the object. One is set only while it does not play.</summary>
    public static void Give(GameObject of, int seed) {
        var systems = of.GetComponentsInChildren<ParticleSystem>(true);
        for (var i = 0; i < systems.Length; i++) {
            if (systems[i].isPlaying) systems[i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
            systems[i].useAutoRandomSeed = false;
            systems[i].randomSeed = BulletSeeds.Nth(seed, i);
            systems[i].time = 0f;
        }
    }
}
