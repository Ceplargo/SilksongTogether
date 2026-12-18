namespace SSMP.Game.Client.Save;

/// <summary>
/// What an arriving saved value does to a live lever (Lever_tk2d) in this game.
/// </summary>
internal enum LeverArrival {
    /// <summary>The game's own load of the value (PersistentBoolItem.PreSetup): a lever loaded on sends its gates
    /// ACTIVATE, which opens them at once with no sequence, as when a room loads with the lever pulled.</summary>
    Load,
    /// <summary>Nothing: this game's lever is on already (its own hit, or the copy of the other player's swing).</summary>
    Nothing,
    /// <summary>The lever's own hit (LeverHit.Play): its sound, and after its delay its gates' opening sequence.</summary>
    Hit
}

/// <summary>
/// What an arriving saved value does to a live StateChangeSequence (a bell shrine's) in this game.
/// </summary>
internal enum SequenceArrival {
    /// <summary>The game's own load of the value (PersistentIntItem.PreSetup): its sequence returns to that state, and
    /// with its complete bool set jumps to its last, as when a room loads after the shrine was rung.</summary>
    Load,
    /// <summary>Nothing: this game's sequence is there already (its own lever hit, or the copy's).</summary>
    Nothing,
    /// <summary>Its states up to the value entered as the doer's game entered them (SetState, not returning).</summary>
    Play
}

/// <summary>
/// A lever another player turned on plays its own hit here, once, as the game alone plays it: loading the value
/// jumped Bone_01's Great Bone Gate open in both games with none of its opening sequence (0.3.21 Part C).
/// </summary>
internal static class PersistentApply {
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static LeverArrival ForLever(bool arriving, bool activated) =>
        !arriving ? LeverArrival.Load : activated ? LeverArrival.Nothing : LeverArrival.Hit;

    /// <summary>
    /// Whether an arriving value for a gate is left to its own lever here: one already on opens it with its sequence,
    /// which saves the gate open as it starts (Bone_04's Bone Gate jumped open mid-way in the game whose lever's delay
    /// ran later).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LeftToItsLever(bool arriving, bool leverOn) => arriving && leverOn;

    /// <summary>
    /// Whether an arriving value plays a plain Lever's own hit (LeverHit.Play): the item's own Lever, or (0.7 sounds A,
    /// E7) a child Lever that saves its value in the item. Greymoor_06's drop platform is saved by its child lever, and
    /// the arrived value's DROP dropped it at once, about 1 s before the doer's own, whose lever waits its delay first.
    /// </summary>
    public static bool PlaysItsLever(bool ownLever, bool childLeverSaves) => ownLever || childLeverSaves && ChildLevers();

    /// <summary>
    /// What an arriving value does to a child lever that saves its parent's item (0.7 sounds A, E7; the project's
    /// ruling): a live arrival plays its hit as ForLever, its delay first; one that came with the join's snapshot is
    /// the game's own load, with no wait (the platform fell long ago). A room's entry loads its values from SceneData,
    /// which never comes here.
    /// </summary>
    public static LeverArrival ForChildLever(bool arriving, bool activated, bool joining) =>
        joining ? LeverArrival.Load : ForLever(arriving, activated);

    /// <summary>The switch the twin skips (a skipped bool method returns false): a child lever's value drops at once.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ChildLevers() => true;

    /// <summary>
    /// Whether an arriving win for a wave arena is left to the arena here: one that started (its own count or the
    /// room's follow ends it) or already ending (its own end opens its gates after its pause). Loading it completes it
    /// at once with a quick gate open: Bone_18's gates opened 4 s early in the host's game, which the game alone never
    /// does. One that never started here (its player came in after) loads it.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LeftToItsArena(bool arriving, bool started, bool completed) => arriving && (started || completed);

    /// <summary>
    /// What an arriving value does to a StateChangeSequence: a live one behind it plays its states as the doer's game
    /// did. Loading it set the Bellshrine's sequence returning: its lever's hit had set the complete bool already, so the
    /// other game jumped to the last state with none of the sequence (the sweep read 2 in the doer's game, 3 in the
    /// other, both doers; probe_bell_sequence). One not live here loads it.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static SequenceArrival ForSequence(int arriving, int current, bool live) =>
        !live ? SequenceArrival.Load : arriving > current ? SequenceArrival.Play : SequenceArrival.Nothing;

    /// <summary>
    /// Whether an arriving value for a BreakableHolder (a shell shard fossil: it saves its hits left) plays its hits
    /// here: a live one with more hits left. Loading it broke Bone_04's Tiny Front (2) in the host's game before the
    /// copy of the friend's swing reached it, with no hit, sound or shake (the shake rows' sweep, friend the doer).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ForHolder(int arriving, int hitsLeft, bool live) => live && arriving < hitsLeft;

    /// <summary>
    /// Whether an arriving value for a RosaryCache (a rosary string: it saves its hits) is owed here as hits: a live one
    /// with fewer. Loading it hid the beads with no fling, so this game never spawned them: Bone_01c's
    /// rosary_string_small_half (1), the friend's hit arriving 10 to 20 ms before the copy of the friend's swing
    /// (Task 12, run 2026-11-10_023548: the host's game 0 pieces, the friend's 2).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ForCache(int arriving, int state, bool live) => live && arriving > state;

    /// <summary>
    /// (0.7 hits) Whether another player's copy could still strike a RosaryCache here, so its owed hits wait for that swing:
    /// nearest, the closest other player's copy in this room (infinity with none), is within <see cref="StrikeReach"/>, or
    /// an attack of theirs is still out (attackOut: a swing under way, a thrown tool, a Silk Spear, a Rune Rage blast).
    /// Otherwise nobody's swing is coming: a world object struck it in the game that runs the room. Moorwing's sickles
    /// struck two strings in Greymoor_05, and this game's beads fell 0.5 s late for a swing nobody made (NOTES 2685). An
    /// unknown distance waits.
    /// </summary>
    public static bool WaitsForSwing(float nearest, bool attackOut) =>
        attackOut || !(nearest > StrikeReach) || !SkipsWait();

    /// <summary>The switch struck_world_hit+wait skips: every owed hit waits, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SkipsWait() => true;

    /// <summary>
    /// How near another player's copy must be for a swing not begun here yet to reach a thing. The farthest of every crest's
    /// swings, down strikes and charged strikes is the Beast crest's charged one, 8.4 units from the copy
    /// (probe_strike_reach, NOTES 2686); the copy is 0.1 s behind its player at lag 50, 3 units at 30 units a second, and
    /// the rest is room. What reaches farther (Silk Spear, 16 units) is out before it lands, so it counts as attackOut.
    /// </summary>
    public const float StrikeReach = 13f;

    /// <summary>
    /// (0.3.23) Whether this game skips a hit on a struck thing (a BreakableHolder or a RosaryCache: each saves its hit
    /// count): a world object's (world: BlockedHits.World, a Dock Flyer's lava rock) in a following game (not sceneHost,
    /// not alone); the game that runs the room takes it and sends it. A player's hit counts in every game (this game's
    /// hero's, or the copy of another's swing, whose arriving value then plays nothing more). False is the old rule, so
    /// CoopQA skip switches it off (struck_world_hit's twin). Each game's copy of a rock falls its own way: the
    /// following game's DF Lava Rock took Dock_02's Song Shard Barrel 2 to 1 in all three of its orders, sent it, and the
    /// save kept it (Task 12, runs 2026-11-14_013330-world-pair3 to 5).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SkipsHit(bool world, bool sceneHost, bool alone) => world && !sceneHost && !alone;

    /// <summary>
    /// (0.4) Whether an arriving break for a Breakable (a plank wall, a spool) breaks the live object here, with the
    /// game's own Breakable.BreakSelf: a live, unbroken one. Setting its isBroken flag alone left Greymoor_16's plank
    /// wall standing with its Hero Solid in the host's game when the friend broke it and the copy of its swings missed
    /// (NOTES 515, run 2026-11-15_231644-pair3). False is the old rule (the flag alone), so CoopQA skip switches it off
    /// (breakable_arrives' twin). One not live here takes the flag, which the room's load reads.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ForBreakable(bool arriving, bool broken, bool live) => arriving && !broken && live;

    /// <summary>
    /// (0.6 world A) Whether an arriving break for a silk pod (SilkcatcherPlant) breaks it here and marks it broken: one
    /// not broken here. The game marks a pod broken (its destroyed flag, which its save reads) only on a nail hit; the
    /// load of a saved True only hides it, so Clover_03's Clover_Silk_Pod, broken by the friend's nail, saved False in
    /// the host's game on leaving the room and True in the friend's (enemies A's sweep, NOTES 1225). False is the old rule
    /// (the load), so CoopQA skip switches it off (silk_pod_arrives' twin).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ForSilkPod(bool arriving, bool destroyed) => arriving && !destroyed;

    /// <summary>
    /// (coop, 0.5 enemies B) Whether a saved object's change goes to the other games: only one the game itself saves.
    /// Hang_04's floor tiles (SmashableTile, cracked by the Song Heavy Sentry's slam) have a save condition that is not
    /// met, so the game alone skips them on leaving the room and they are whole on the next visit; sent, each crack went
    /// straight into the other game's save, and each game kept only the other's cracks (probe_smash_floor).
    /// </summary>
    public static bool SendsChange(bool gameSaves) => gameSaves || !LeavesUnsavedHere();

    /// <summary>Not inlined: the twin skips it, which gives false (every change sent, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LeavesUnsavedHere() => true;

    /// <summary>
    /// (coop, 0.5 enemies B) Whether a change held unsent (<see cref="SendsChange"/>) goes out now: its save condition is
    /// met. Hang_04's floor tiles save once its arena is won (hang04Battle), so the game alone keeps the cracks of a won
    /// room; held from before the win, each game saved only its own cracks on leaving (smash_floor (13), the Heavy
    /// Sentry's row).
    /// </summary>
    public static bool SendsHeld(bool held, bool gameSaves) => held && gameSaves && SendsHeldOnceSaved();

    /// <summary>Not inlined: the twin skips it, which gives false (a held change never sent, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsHeldOnceSaved() => true;

    /// <summary>(coop, 0.5 enemies B) Not inlined: the per-frame send of a held change; a probe skips it so the room's
    /// save is the only way out (probe_smash_floor PROBE_FORCE=leave).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsHeldEachFrame() => true;

    /// <summary>
    /// (coop, 0.5 enemies B) Whether a saved bool the game's own FSM writes straight to the save
    /// (SetPersistentBoolSaveData) goes to the other games: a synced one. A story clear-out (Library_09's Garmond scene,
    /// the Song Knight's in Hang_02, Song_02, Song_25, Song_27, Hang_07's grand reeds) writes its room's pilgrims and
    /// reeds dead that way, which SSMP never saw: each game kept them in its own save only (World A's probe_fsm_saves).
    /// </summary>
    public static bool SendsFsmWrite(bool synced) => synced && SendsFsmWrites();

    /// <summary>Not inlined: the twin skips it, which gives false (the write stays in its own game, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SendsFsmWrites() => true;

    /// <summary>
    /// (0.7 sounds A, NOTES 1722) Whether an arriving value for a PersistentPressurePlate plays its own press here (its
    /// plate down, then Activate: each gate's Gate.Open with its 2.4 s animation and sound, its FSM gates' OPEN): a live
    /// one not down yet. The load (StartActivated: Gate.Opened) snapped Shellwood_02's large gate open at once in the
    /// other game (NOTES 531). One not live loads it; one down already (its own hero's press) does nothing more.
    /// </summary>
    public static bool PressesPlate(bool arriving, bool activated, bool live) =>
        arriving && !activated && live && PressesPlates();

    /// <summary>Not inlined: a twin skips it, which gives false (the plate's value loads: its gate snaps open).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PressesPlates() => true;
}
