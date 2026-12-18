namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.3.21) A Geo Rock's hits left, sent by the scene host's game, held a moment before this game's live rock takes it.
/// This game's rock also takes the hit of the other player's attack copy, a moment after the count arrives; setting
/// the count at once and then counting that hit took two hits off for one, so a rock the scene host broke on its third
/// hit broke on the second here (probe_geo_rock: the count 2 arrived 11 ms before this game's own hit made it 1). The
/// newest count waits <see cref="GraceS"/> and is set only if the live rock still differs then (a hit the copy missed).
/// </summary>
internal sealed class GeoRockHold {
    /// <summary>How long a count waits for the copy's own hit (the network and a swing's travel, well under one swing
    /// apart: 0.44 s between the sweep's swings).</summary>
    public const float GraceS = 0.5f;

    private int _value;
    private float _due = -1f;
    private int _paid;

    /// <summary>Each room's live rocks' holds, for the hit hook (GamePatcher): the rock's GeoRock its key.</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, GeoRockHold> Rocks = new();

    /// <summary>A count arrived at now; it replaces a higher one still waiting (a resent older count does not).</summary>
    public void Received(int value, float now) {
        _value = _due < 0f ? value : System.Math.Min(_value, value);
        _due = now + GraceS;
    }

    /// <summary>(0.7 looks) This game's rock played that many missed hits: their own copies may still land.</summary>
    public void Paid(int hits) => _paid += hits;

    /// <summary>
    /// (0.7 looks) Whether this game's rock leaves out a hit landing on it: not this player's own (own), and one of those
    /// already paid, whose copy landed after its count's wait. A copy that never came leaves the next one out instead,
    /// and that hit's count pays it <see cref="GraceS"/> later.
    /// </summary>
    public bool LeavesOut(bool own) {
        if (own || _paid <= 0 || !PaysOnce() || !Holds()) return false;
        _paid--;
        return true;
    }

    /// <summary>(0.7 looks) Whether a count arriving now pays the hits it names: only with this player in the room
    /// (entered: their walk in is over), never from the join's own values.</summary>
    public static bool PaysNow(bool joining, bool entered) => !joining && entered || !PaysInRoomOnly();

    /// <summary>Whether a paid hit's late copy is left out (the geo_rock_pays check's twin +late skips it).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PaysOnce() => true;

    /// <summary>Whether only a count arriving with this player in the room pays (geo_rock_pays' twin +entry skips it).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PaysInRoomOnly() => true;

    /// <summary>The count to set on the live rock at now (whose hits left are local), or null: none waiting, not due
    /// yet, or the rock already at it.</summary>
    public int? Due(float now, int local) {
        if (_due < 0f || now < _due) return null;
        _due = -1f;
        // (0.3.21) hits only go down: a count above this game's is an older hit's, and setting it undid this game's own
        // newer hit (Bone_01c's Geo Rock 1 (1), the friend the doer, 2026-11-10_180008-world-pair3)
        return _value < local || !CountsGoDown() && _value != local ? _value : null;
    }

    /// <summary>Whether arriving counts are held, and a paid hit's copy left out (the geo_rock_hits check's twin skips
    /// it: set at once and the copy's hit taken too, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Holds() => true;

    /// <summary>The hits an arrived count has this game's rock still take, each played as the game's own. (0.3.21) A 0
    /// on a rock that still stands here breaks it (its Hits variable set to 0 left the rock in Idle: Bone_01c's Geo Rock
    /// 1 (1), 2026-11-10_180008-world-pair3). (0.7 looks, NOTES 2785) Every other hit it missed is played too: only
    /// lowering the count left this player without the hit's rosaries (Bone_04's Geo Rock 3, hit by a Rock Roller's bomb
    /// in the other game alone, 2026-12-17_054439-enemies-pair2).</summary>
    public static int Owed(int local, int arrived) =>
        arrived >= local || !CountsGoDown() ? 0 : Pays() ? local - arrived : arrived == 0 ? 1 : 0;

    /// <summary>Whether each missed hit is played (the geo_rock_pays check's twin skips it: the count set, only an
    /// arrived 0 one hit, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Pays() => true;

    /// <summary>Whether a held count only lowers this game's and an arrived 0 breaks a standing rock (the
    /// geo_rock_follow check's twin skips it: any differing count set, the count only, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool CountsGoDown() => true;
}
