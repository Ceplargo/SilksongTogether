using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.5 enemies A E7) A copy made at the scene's root and the game's ConstrainPosition on it. One that clamps in
/// local space read the copy's world place as if it were the original's place under its parent: Library_02's Song Reed
/// stands at x 86.10 under its wave (local x -1.74, inside its limit of 5), and the friend's copy, at the root, was held
/// at x 5.00, 81 units from the host's, in every run (NOTES 728). The copy's place comes from the host's original,
/// already clamped there, so such a clamp is switched off on the copy. A clamp in world space, or on a copy's child
/// (still under its own parent), reads the same in both games and stays. Unity-free, so it is tested without the game.
/// </summary>
internal static class CopyClamps {
    /// <summary>Whether a ConstrainPosition on a copy is switched off.</summary>
    public static bool Frees(bool isRootCopy, bool localSpace) => isRootCopy && localSpace && FreesLocalClamp();

    /// <summary>The switch the twin skips (a skipped bool method returns false): the copy keeps its clamp, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FreesLocalClamp() => true;

    /// <summary>
    /// (coop, 0.7 hits) Whether a copy gets SSMP's placed spot back before a physics step: the game's ConstrainPosition
    /// on it (clamped) moved it after SSMP placed it (moved). The Last Judge at her arena's edge: the clamp draws her up to
    /// 1.1 units from her body in both games, but the scene host's physics steps her body (her Censer Slam hits at
    /// x 36.85, y 22.64) where the copy's took the clamp (36.35, 23.64), 1.1 apart (slam print 2, 175632-pair2).
    /// </summary>
    public static bool PlacesForPhysics(bool clamped, bool moved) => clamped && moved && HitsWherePlaced();

    /// <summary>
    /// (coop, 0.7 looks, NOTES 2787) Whether the scene host's body is past this clamp, from its newest sent place and the
    /// answer before: outside the limits it is; on a limit it may be (a frame with no physics step sends the clamp's drawn
    /// spot), so the answer stays; anywhere else it is not. The Phantom's body sinks up to 1.4 units under her clamp as
    /// she lands from a plunge, with no box on. Her body box came on with her back at 104.0 in the host's game, but the
    /// copy's smoothing was still below and put its box up to 1.4 under the limit for up to 0.06 s
    /// (2026-12-17_061752-sweep-pair4).
    /// </summary>
    public static bool HostPast(bool before, float x, float y, bool constrainX, float xMin, float xMax, bool constrainY,
        float yMin, float yMax) =>
        OutsideClamp(x, y, constrainX, xMin, xMax, constrainY, yMin, yMax) ||
        before && (constrainX && (OnLimit(x, xMin) || OnLimit(x, xMax)) ||
                   constrainY && (OnLimit(y, yMin) || OnLimit(y, yMax)));

    /// <summary>
    /// (coop, 0.7 looks, NOTES 2787) Where a copy's smoothing is placed along one axis of its clamp: inside the limits
    /// while the scene host's body is not past them (HostPast), else where it is, for PlacesForPhysics. Placed, not left
    /// to the clamp: PlacesForPhysics and a carried object's DrawShift both undo what the clamp moved after the placing.
    /// </summary>
    public static float Placed(float at, bool constrains, float min, float max, bool hostPast) =>
        !constrains || hostPast || !LeavesWithHost() ? at : at < min ? min : at > max ? max : at;

    private static bool OnLimit(float at, float limit) => System.Math.Abs(at - limit) < 0.01f;

    /// <summary>The switch the twin skips (phantom_burst+land): the copy is placed where its smoothing is, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LeavesWithHost() => true;

    /// <summary>The switch the twin skips: the copy's physics keeps the clamp's spot, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HitsWherePlaced() => true;

    /// <summary>
    /// (coop, 0.7 sounds A; the project's ruling on Sounds B's slam print r1) Where a stage object the copy carries
    /// (a child of it) is drawn in a frame the game's ConstrainPosition moved the copy: the copy's place plus the scene
    /// host's offset of it from its body in the same update, or null (the twin: carried by the clamp, as before). SSMP
    /// placed the Last Judge's Censer Slam at the host's sent place but her body by its smoothing; the clamp then moved
    /// her body to her arena's edge and carried the slam with it, drawn 1.1 units past the host's (the friend's 41.12
    /// against the host's 39.70, slam print r1, 2026-12-12_123616). The host sends both places from one frame, so the
    /// offset is hers, and her clamped body plus it is where her game draws it.
    /// </summary>
    public static (float X, float Y)? CarriedAt(float bodyX, float bodyY, float hostX, float hostY, float hostBodyX,
        float hostBodyY) => DrawsCarried() && !float.IsNaN(hostBodyX) && !float.IsNaN(hostBodyY)
        ? (bodyX + hostX - hostBodyX, bodyY + hostY - hostBodyY)
        : null;

    /// <summary>
    /// (coop, 0.7 sounds A) Whether the scene host's enemy place lies outside a copy's clamp limits: there the host's clamp
    /// draws her at its edge and her carried objects with her, while the copy's body, smoothed inside its limits, leaves
    /// them at the host's unclamped sent place (slam_wall lag 50 run 1, 2026-12-12_162806: her body at 6.94 against xMin
    /// 8.54, the friend's copy at 8.74, its slam 1.6 units off the host's). False with no host place (NaN).
    /// </summary>
    public static bool OutsideClamp(float x, float y, bool constrainX, float xMin, float xMax, bool constrainY, float yMin,
        float yMax) => !float.IsNaN(x) && !float.IsNaN(y) &&
                       (constrainX && (x < xMin || x > xMax) || constrainY && (y < yMin || y > yMax));

    /// <summary>The switch the twin skips: a carried stage object is drawn where the copy's clamp carried it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsCarried() => true;
}
