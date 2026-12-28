using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits) A copy's hurt box the scene host turned on and off again before a physics step of the other game ran
/// with it keeps its on until one has: two updates bunched by the network's jitter came in one frame, or a box of two or
/// three frames went off before the physics step, so Lace's Combo Slash went on and off where no physics step or hit-log
/// sample saw it (lag 50: 2 of 2 and 2 of 7 missing in the copy, NOTES 1667 (7)). Its off waits for the next frame
/// after a physics step.
/// </summary>
internal static class ShortBox {
    /// <summary>Whether a box's off waits: it went on when the last physics step was at onAt, and none has run since.
    /// </summary>
    public static bool HoldsOff(float onAt, float fixedNow) => fixedNow <= onAt && Follows();

    /// <summary>The switch the twin skips (a skipped bool method returns false): every off is applied as it comes.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    /// <summary>Whether a snapshot shows a box's on that never came: the scene host's count of the box's ons moved
    /// since the last snapshot taken (seen; -1 for none yet) while the box is off in this one.</summary>
    public static bool LostOn(int seen, byte now, bool on) => seen >= 0 && seen != now && !on && ShowsLostOn();

    /// <summary>The switch the lost-on twin skips: a box whose on snapshot was lost never shows.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsLostOn() => true;

    /// <summary>(0.7 hits, the Phantom's Dragoon Down Damager) Whether a box is live: its object and its component on
    /// and every parent active. Her Damager's own object stays on all fight while its parent "Dragoon Down" switches,
    /// so counting its own object's ons counted none and a lost on never showed (NOTES 2665).</summary>
    public static bool Live(bool active, bool enabled, bool parentsActive) => active && enabled && parentsActive;

    /// <summary>(0.7 hits) lost_on's forced loss, skipped in the scene host's game: while a box that went on since the
    /// last sent snapshot is still on, no snapshot goes out, so its on is lost for certain and the next one carries the
    /// off and the moved count. Always true in play.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsOn() => true;

    /// <summary>Seconds lost_on's forced loss holds snapshots back for a box still on: a short box's on is lost for
    /// certain, a box that goes on and stays (counted by liveness: a parent's children) only waits.</summary>
    public const float LoseS = 0.5f;

    /// <summary>(0.7 hits, the Beastfly's Wall Slam Damager at lag 50, 2026-12-11_152605) Whether a damager update's
    /// off that ends a marked wait shows the box first: the replay carrying its on was lost and the scene host's off
    /// came within SwitchOnWait.HoldS, so the copy's box was never shown. It shows until a physics step has run with
    /// it, as a lost on does.</summary>
    public static bool ShowsCutWait(bool waiting, bool on) => waiting && !on && ShowsCut();

    /// <summary>The switch blade_size+cut's twin skips: an off that ends a marked wait leaves the box never shown.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsCut() => true;

    /// <summary>(0.7 hits, the Phantom's Dragoon Down Damager, 2026-12-12_193523-pair3) Whether a lost on's box lifted
    /// out of a parent that is off here stays lifted at a new snapshot: its off is still held (holding), its on count
    /// has not moved since the last snapshot taken (seen), the box is still off in this one (on: live, the parent it
    /// was lifted from included), and no physics step has run with it. The scene host repeats its boxes every 0.05 s,
    /// so a second snapshot could come before that step, and put the box back under its parent unseen.</summary>
    public static bool KeepsLift(bool holding, int seen, byte now, bool on, float onAt, float fixedNow) =>
        holding && seen == now && !on && HoldsOff(onAt, fixedNow) && KeepsLifted();

    /// <summary>The switch lost_on+second's twin skips: every snapshot puts a lifted box back under its parent.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsLifted() => true;

    /// <summary>(0.7 hits, the Phantom's Dragoon Down, 2026-12-16_182534-sweep-pair2) Whether a snapshot switches a box's
    /// object or the box on, so its hold starts: the object alone counts, as its hurt component can be off while a
    /// child's box shows with it.</summary>
    public static bool ComesOn(bool wasActive, bool wasEnabled, bool active, bool enabled) =>
        active && !wasActive || active && enabled && !wasEnabled;

    /// <summary>(0.7 hits) Whether a snapshot's switch-off of a box, or of its object alone, waits for a physics step.
    /// </summary>
    public static bool HoldsSwitch(bool wasActive, bool wasEnabled, bool active, bool enabled, float onAt, float fixedNow) =>
        (wasActive && wasEnabled && !(active && enabled) || wasActive && !active && HoldsObjects()) &&
        HoldsOff(onAt, fixedNow);

    /// <summary>The switch short_box+parent's twin skips: an object whose own box is off goes off as it comes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsObjects() => true;

    /// <summary>(0.7.2, NOTES 3012) Whether a held off is applied by the copy's own game once its physics step has run,
    /// and not only at the scene host's next word: always for an object whose own box is off, and for a box that is on
    /// too. A lost on's box shows as its off comes, so with that next word lost as well it went on hurting.</summary>
    public static bool ReleasesItself(bool copyOn) => !copyOn || EndsAlone();

    /// <summary>The switch lost_on+alone's twin skips: a box that is on waits for the scene host's next word.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EndsAlone() => true;

    /// <summary>(0.7.3, a Bay Prawn that dives back in as its slash starts, NOTES 3700) How far, in degrees, a held box is
    /// turned back about its body's place, so that a turn that came in its hold leaves the box at the angle it had: from
    /// the body's angle then and now. Mirrored: under parents flipped once, a turn of its own goes the other way round.
    /// </summary>
    public static float TurnBack(float then, float now, bool mirrored) {
        var turn = ((then - now) % 360f + 540f) % 360f - 180f;
        if (turn is > -0.01f and < 0.01f || !KeepsAngle()) return 0f;
        return mirrored ? -turn : turn;
    }

    /// <summary>The switch short_box+turn's twin skips: a held box turns with its body.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsAngle() => true;

    /// <summary>(0.7.3, a pirate Cannon's muzzle flash, NOTES 3674) A hurt box this short or shorter that switches itself
    /// off (DeactivateAfterDelay) runs its own time from when the object above it shows in the copy.</summary>
    private const float OwnS = 0.1f;

    /// <summary>Until when (this game's clock, now) such a box that a replay just showed is left to its own timer, or 0:
    /// not a very short one, or the scene host's went on (its count moved) longer ago than a replay sent again needs.
    /// </summary>
    public static float OwnUntil(float now, float timer, float sinceOn) =>
        timer is > 0f and <= OwnS && sinceOn <= SwitchOnWait.Window ? now + timer : 0f;

    /// <summary>Whether the scene host's off (active false) is left out, the box's own timer still running.</summary>
    public static bool LeavesOff(bool active, float now, float ownUntil) =>
        !active && now < ownUntil && TimesItself();

    /// <summary>The switch short_box+timer's twin skips: every off is applied as it comes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TimesItself() => true;

    /// <summary>(0.7.1, the Coral Judge's swings, NOTES 2886) Whether a child update's off of a copy's box waits: the box
    /// is shown and no physics step has run with it. Her children's states came in the same frame as the box's on, and
    /// put it out unseen while its own off was held.</summary>
    public static bool HoldsChildOff(bool shown, float onAt, float fixedNow) =>
        shown && HoldsOff(onAt, fixedNow) && HoldsForChildren();

    /// <summary>The switch judge_shield+swings' twin skips: a child update's off is applied as it comes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsForChildren() => true;

    /// <summary>The held off a child update's off makes: the object off, the rest as already held or as the box is.
    /// </summary>
    public static (byte Dealt, bool Active, bool Enabled) ChildOff((byte Dealt, bool Active, bool Enabled)? held, byte dealt,
        bool enabled) => (held?.Dealt ?? dealt, false, held?.Enabled ?? enabled);
}
