namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7 looks) Other games: the depth a copy's place update gives it. It was the scene's own original's depth,
/// and the smoother then wrote the update's depth every frame. The Fourth Chorus wakes in Remeet Roar (SetPosition z 20,
/// then AnimatePositionTo 1.55): her copy replays the z 20 and her original, held by HiddenFsms, can run it too, but
/// neither runs the climb back, which ZPositionComponent sends only while the host's depth changes. So her copy was
/// steered back to z 20 every frame, far back and blurred, in about four runs of five in either order. An entity whose
/// depth the host sends (ZPosition) takes that word in its place updates, and its smoother is told each new depth.
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class CopyDepth {
    /// <summary>The depth of a place update: the host's last depth word (told) when one came and the copy has no
    /// parent (the word is a world depth); else the original's, as before.</summary>
    public static float Of(float? told, bool hasParent, float originals) =>
        !hasParent && told is { } z && FollowsTold() ? z : originals;

    /// <summary>How often the scene host sends a depth that holds still again (s).</summary>
    public const float ResendS = 1f;

    /// <summary>Whether the scene host sends its depth word this frame: on a change, and again each ResendS while it
    /// holds still. Sent only on a change, a word lost or overtaken by an older one under lag left a copy at a
    /// mid-climb depth for the whole fight (the Fourth Chorus at 3.42, lag 50 friend first).</summary>
    public static bool Sends(bool changed, float sinceSent) => changed || FollowsTold() && sinceSent >= ResendS;

    /// <summary>(coop, 0.7 looks) Whether the scene host sends its depth word this frame for an enemy the game gives a
    /// depth of its own (SetZ, SetZRandom): its first one, each change, and the last one once more ResendS after it
    /// (a fading enemy's last word overtaken by an older one is put right), then nothing while it holds still. The server
    /// keeps the last word for a player who comes in later.</summary>
    public static bool SendsSettling(bool changed, float sinceSent, ref bool settled) {
        if (changed) {
            settled = false;
            return true;
        }

        if (settled || sinceSent < ResendS) return false;
        // the first word is no repeat: nothing was sent before it
        settled = true;
        return true;
    }

    /// <summary>(coop, 0.7 looks, NOTES 2716) Whether every enemy with a SetZ or SetZRandom sends its depth. The game
    /// gives most enemies a random depth from 0.006 to 0.007, behind the hero's 0.004; a copy stayed at its original's,
    /// often 0, and was drawn over that player's own Hornet. The twin skips it (false): no depth sent, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsGameDepth() => true;

    /// <summary>(coop, 0.7 looks, NOTES 2717) Whether an enemy without a SetZ sends its depth once its own states move it
    /// (the Ant Trapper bursting out of the background, 12 to 0.006). The twin skips it (false): never sent, as
    /// before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsStateDepth() => true;

    /// <summary>(coop, 0.7 looks) Whether an enemy starts as if its depth were sent already (SendsSettling): one
    /// without a SetZ stands where its original in the other games stands, so it sends nothing until it moves.</summary>
    public static bool StartsSettled(bool ownDepth) => !ownDepth;

    /// <summary>(coop, 0.7 looks) Whether a depth moved from the last one sent: not by rounding alone, which a moving
    /// parent makes (a word each frame).</summary>
    public static bool Moved(float last, float now) => System.Math.Abs(now - last) > 0.00001f;

    /// <summary>(coop, 0.7 looks) Whether a game taking the room over keeps the depth it was told. The twin skips it
    /// (false): the original's SetZ picks another one.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool KeepsDepth() => true;

    /// <summary>The switch the twin skips (a skipped bool method returns false): the original's depth in place updates
    /// and no depth for the smoother, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool FollowsTold() => true;
}
