using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 hits, NOTES 3026) The wheels of the Cogwork Dancers' room. Each game turned them from when it loaded the
/// room, and each only while it was on that game's camera, so no two games showed them alike. They go by the clock the
/// scene host's beats carry instead (<see cref="DanceBeatComponent"/>).
/// </summary>
internal static class DanceWheels {
    private static readonly AccessTools.FieldRef<VectorCurveAnimator, float>
        Elapsed = AccessTools.FieldRefAccess<VectorCurveAnimator, float>("elapsed"),
        Duration = AccessTools.FieldRefAccess<VectorCurveAnimator, float>("duration");

    private static readonly AccessTools.FieldRef<VectorCurveAnimator, bool>
        Loop = AccessTools.FieldRefAccess<VectorCurveAnimator, bool>("loop"),
        PlayOnEnable = AccessTools.FieldRefAccess<VectorCurveAnimator, bool>("playOnEnable"),
        Animating = AccessTools.FieldRefAccess<VectorCurveAnimator, bool>("isAnimating");

    private static readonly AccessTools.FieldRef<VectorCurveAnimator, Vector3?>
        StartAngle = AccessTools.FieldRefAccess<VectorCurveAnimator, Vector3?>("initialVector");

    private static readonly AccessTools.FieldRef<VectorCurveAnimator, Vector3>
        Offset = AccessTools.FieldRefAccess<VectorCurveAnimator, Vector3>("currentOffset");

    private static readonly System.Func<VectorCurveAnimator, Vector3> Shown =
        AccessTools.MethodDelegate<System.Func<VectorCurveAnimator, Vector3>>(
            AccessTools.PropertyGetter(typeof(VectorCurveAnimator), "Vector"));

    private static readonly System.Action<VectorCurveAnimator, Vector3> Show =
        AccessTools.MethodDelegate<System.Action<VectorCurveAnimator, Vector3>>(
            AccessTools.PropertySetter(typeof(VectorCurveAnimator), "Vector"));

    /// <summary>Not inlined: the twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TurnsAlike() => true;

    /// <summary>The room's wheels that turn steadily from its load on; one that a fight's event starts is left out.</summary>
    public static VectorCurveAnimator[] Find() => UnityEngine.Object
        .FindObjectsByType<CurveRotationAnimation>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .Where(w => w.gameObject.scene.name.StartsWith("Cog_Dancers") && Loop(w) && PlayOnEnable(w) && Duration(w) > 0)
        .ToArray<VectorCurveAnimator>();

    /// <summary>Not inlined: the twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CogsAlike() => true;

    /// <summary>A late beat's clock is moved on by what it lost (DanceBeatComponent.Sender). Not inlined: the twin
    /// skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ClockHolds() => true;

    /// <summary>
    /// (coop, 0.7.1 hits, NOTES 3077) The six Wind Up cogs. A dancer's windup turns them from where they stand and stops
    /// them where they are, in steps of 3.3 degrees, so each game's stop could land a step from another's, and over a fight
    /// they stood apart (1.5 degrees after 150 s). The scene host's beats carry their angles; the other games set theirs.
    /// The same order in every game: by their wheel set's name, then their own.
    /// </summary>
    public static VectorCurveAnimator[] FindCogs() => UnityEngine.Object
        .FindObjectsByType<VectorCurveAnimator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .Where(c => c.gameObject.scene.name.StartsWith("Cog_Dancers") && c.transform.parent != null &&
                    c.transform.parent.name.StartsWith("Wind Up Cogs") &&
                    c.transform.parent.parent != null && c.transform.parent.parent.name == "pivot")
        .OrderBy(c => c.transform.parent.name, System.StringComparer.Ordinal)
        .ThenBy(c => c.name, System.StringComparer.Ordinal)
        .ToArray();

    /// <summary>The angle each cog stands at, or NaN while it turns.</summary>
    public static float[] Angles(VectorCurveAnimator[] cogs) =>
        cogs.Select(c => c == null || Animating(c) ? float.NaN : Shown(c).z).ToArray();

    /// <summary>Sets each cog that stands here to the angle it stands at in the scene host's game.</summary>
    public static void Stand(VectorCurveAnimator[] cogs, float[] angles) {
        for (var i = 0; i < cogs.Length && i < angles.Length; i++) {
            var cog = cogs[i];
            if (cog == null || float.IsNaN(angles[i]) || Animating(cog)) continue;
            var shown = Shown(cog);
            if (Mathf.Abs(Mathf.DeltaAngle(shown.z, angles[i])) < 0.01f) continue;
            shown.z = angles[i];
            Show(cog, shown);
            // its next windup starts from here, as it keeps it (resetOnPlay off)
            if (StartAngle(cog).HasValue) StartAngle(cog) = shown - Offset(cog);
        }
    }

    /// <summary>Brings each wheel to where it is at this clock.</summary>
    public static void Turn(VectorCurveAnimator[] wheels, float clock) {
        foreach (var wheel in wheels) {
            if (wheel == null) continue;
            // off camera it stands still: it is put there, so that it comes on camera right
            Elapsed(wheel) = DanceDives.TurnedTo(Elapsed(wheel), Duration(wheel), clock,
                wheel.ShouldUpdate ? Time.deltaTime : float.MaxValue);
        }
    }
}
