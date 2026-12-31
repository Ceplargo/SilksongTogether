using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.3.23) A takeover (Entity.MakeHost) enters each FSM's state from the scene host's game while the original is
/// still hidden (inactive), then switches it on. Two things went wrong in Coral_02 when the host left (takeover_coral):
/// <list type="bullet">
/// <item>The hanging Blade Spider and the Pilgrim 01 Judge Buddy wait in Ambush Ready, which holds them kinematic. The
/// takeover entered that state, then set every body by TakeoverBodies' rule, which made them dynamic (each has a solid
/// collider): both fell through the floor and died below the room. The body is now set before the states are entered,
/// so a state that sets it has the last word, as in the game.</item>
/// <item>The Pilgrim BellThrower's Patrol walks by a coroutine (WalkLeftRight). Started on the inactive original, Unity
/// refused it and logged an error (no exception, so it was not entered again once the original was on), and it stood
/// still. A state whose coroutine was refused is now entered again after the original is switched on, as a state that
/// threw while inactive already was.</item>
/// </list>
/// Unity-free, so it is tested without the game.
/// shortcut: a refusal is read from Unity's log text; if Unity ever words it differently, re-entry stops (takeover_coral
/// fails on a BellThrower standing still).
/// </summary>
internal static class TakeoverStates {
    /// <summary>
    /// Whether a log line is Unity refusing a coroutine on an inactive object. Unity names the coroutine only when it
    /// was started by name ("Coroutine 'DoCoroutine' couldn't be started because ..."); one started from code reads
    /// "Coroutine couldn't be started because ..." (0.4: a Crawler's walk, so Bone_01's goombas stood still).
    /// </summary>
    public static bool RefusedCoroutine(string message) =>
        message.StartsWith("Coroutine ") && message.Contains(" couldn't be started because ");

    /// <summary>Not inlined: takeover_coral's twin skips it, which gives false (the body set after the states).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SetsBodyFirst() => true;

    /// <summary>Not inlined: takeover_coral's twin skips it, which gives false (a refused state not entered again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EntersRefusedAgain() => true;

    /// <summary>
    /// (coop, 0.4) A velocity a state's entry sets on the hidden original is lost when it is made active: Aqueduct_01's
    /// Swamp Ductsuckers, taken over in Suck R (a SetVelocity2d of 0.76 on entry, then only position checks), had
    /// velocity 0 and stood still (`probe_takeover_fly`, 2026-11-16). Once active, each taken-over state's velocity
    /// actions run their entry again. Not inlined: takeover_rooms' twin skips it, which gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SetsVelocityAgain() => true;

    /// <summary>
    /// (coop, 0.4) A copy made at the scene's root can be moved under a parent later (its FSM's SetParent, copied from
    /// the host: Crawl_07's Crypt Worms under Area_States/Uninfected at (81.0, 38.7)). The takeover took the copy's local
    /// place for its world place, so a worm taken over went from (6.8, 35.9) to (-74.2, -2.8), out of its room (the
    /// takeover pass, 3 of 3; probe_takeover_fly). The original now goes to the copy's world place. Not inlined:
    /// takeover_rooms' twin skips it, which gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlacesByWorld() => true;

    /// <summary>
    /// (coop, 0.4) Whether a state of this lower-case name runs with the init states (EntityInitializer), after
    /// "deparents": a Swamp Mosquito's "Start at Node?" sets its Idle Point and Fly Target free of it, and its Idle Dart
    /// flies at the Idle Point. The hidden original never ran it, so taken over, its Idle Point was still its child and
    /// it flew one way, 14 units in 15 s, until it went (Aqueduct_03's Swamp Mosquito Skinny (6), the takeover pass 3 of
    /// 3; probe_takeover_fly). Not inlined: takeover_rooms' twin skips DetachesNodePoints, which gives false.
    /// </summary>
    public static bool InitsLikeDeparents(string state, string fsm = "", string entity = "") =>
        state == "start at node?" && DetachesNodePoints() || FreesFlySpikePoints(state, fsm, entity) ||
        SetsCoreWhipSign(state, fsm, entity) || FindsClasher(state, fsm, entity);

    /// <summary>
    /// (coop, 0.7.3) Whether this state runs with the init states, after "deparents": a pirate its captain calls again and
    /// again (its Summon Battler) takes the pooled corpse of its deaths in Summon Init, once, a frame after the room is
    /// there. A player who came in later never got it: a called Cannon left no corpse there, and none of the blast, with
    /// its hit box, that the corpse's cannon ends in (Bay_Treasure_Island, 4 of 4 kills; NOTES 3686). An original taken
    /// over had no corpse either, and nobody to tell that it was killed. Every pirate has the state; only two are called.
    /// </summary>
    public static bool ReadiesCalled(string state, bool called) =>
        called && state == "summon init" && ReadiesCalledPirates();

    /// <summary>Not inlined: probe_captain+called skips it, which gives false (the copy leaves no corpse).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ReadiesCalledPirates() => true;

    /// <summary>(coop, 0.7.1 hits) A Cogwork Dancer's Clasher stores itself (Self, where its clash sounds and shows) in
    /// its start state, State 3, which no copy runs (EntityRegistry.RegistersDancerClash).</summary>
    private static bool FindsClasher(string state, string fsm, string entity) =>
        state == "state 3" && fsm == "Do Clash" && entity == "Clasher";

    /// <summary>
    /// (coop, 0.5 enemies A) Whether this state of this FSM (entity: its object's base name, BaseName) runs with the
    /// init states, after "deparents": a Song Automaton Fly Spike's Control waits a frame in Init (NextFrameEvent) and
    /// goes to Deparent, whose SetParents set its Patrol Point and Start Point free where it stands. The hidden original
    /// never ran it, so taken over its points were still its children and moved with it: it stood still in To Patrol V
    /// or flew off at its own child (Cog_08, the Act 2 takeover pass 2 of 2, the host-stays control 2 of 2 passing;
    /// probe_takeover_fly). (0.7.4) Cog_05's background ones, Fly Spike BG, the same (NOTES 4155). The Fly Spikes' Control
    /// only: the Song Handmaiden's Silk Suck and Cradle_03's hands have a Deparent too. Not inlined: its twin skips TakesOverFlySpikes, which gives false.
    /// </summary>
    public static bool FreesFlySpikePoints(string state, string fsm, string entity) => state == "deparent" && fsm == "Control" && IsFlySpike(entity) && TakesOverFlySpikes();

    /// <summary>
    /// (coop, 0.6 enemies A) Whether this state of this FSM (entity: BaseName) runs with the init states, after
    /// "deparents": a Black Thread Core's FSM goes from Init to "Abyss Whip Match Scale Sign", which leaves at once when
    /// the core faces right (SendEventByScale) and otherwise turns its Abyss Whip Attack's x scale so the whip faces
    /// right in the world (MatchScaleSignV2, InvertScaleSign). Its Whip state aims the whip by a world angle, so a copy
    /// that never ran it whipped the opposite way: in a room whose core faces left the friend's whip box stood mirrored
    /// through the core, up to 6.7 units from the host's (Ant_05b 69 of 69 samples, Dust_11's second core 67 of 85;
    /// local/runs/2026-12-04_011657-enemies, 2026-12-04_012240-enemies-pair2). Not inlined: its twin skips
    /// MatchesCoreWhips, which gives false.
    /// </summary>
    public static bool SetsCoreWhipSign(string state, string fsm, string entity) =>
        state == "abyss whip match scale sign" && fsm == "FSM" && entity.StartsWith("Black_Thread_Core") &&
        MatchesCoreWhips();

    /// <summary>(coop, 0.6 enemies A) The switch of SetsCoreWhipSign.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool MatchesCoreWhips() => true;

    /// <summary>
    /// (coop, 0.6 enemies A) Whether a SendEventByScale leaves its state: the event it sends for the sign of the scale it
    /// reads names one. The game then runs none of the state's later actions, so a copy's init runs none either (the
    /// cores' whip state, SetsCoreWhipSign, matches the whip only for a core that faces left).
    /// </summary>
    public static bool ScaleEventLeaves(float scale, string? positiveEvent, string? negativeEvent) =>
        !string.IsNullOrEmpty(scale > 0f ? positiveEvent : negativeEvent);

    /// <summary>
    /// (coop, 0.5 enemies A) The variable a taken-over FSM's Destination is set from when the takeover left it None
    /// (Entity.MakeHost), or null: a Song Automaton Fly Spike's To Patrol V and To Patrol H fly at Destination every
    /// frame, which Start and Patrol set (Pick Destination: Start Point when Returning, else Patrol Point). The takeover
    /// carries no GameObject variable, so one taken over in To Patrol V had none and stood still (Cog_08's Fly Spike
    /// (6), 2 of 2 with the points freed; probe_takeover_fly). The Fly Spikes' Control only.
    /// </summary>
    public static string? DestinationFrom(string fsm, string entity, bool returning) =>
        fsm == "Control" && IsFlySpike(entity) && TakesOverFlySpikes()
            ? returning ? "Start Point" : "Patrol Point"
            : null;

    /// <summary>
    /// (coop, 0.6 enemies A) The child a taken-over FSM's GetChildNum had picked, by the index the takeover carried, or
    /// null when the index is outside the parent's children. The takeover carries no GameObject variable, so a Dragonfly
    /// Large taken over in Move Pos had no Next Node (its Get Child picks Node Index of Nodes Parent): its Move Pos read
    /// the node's place as about (0, 0), flew there through Clover_18's spikes and died, two or three of the nine in
    /// each run (the Act 3 takeover pass, 2026-12-05; probe_dragonfly_nodes). Entity.MakeHost refills such a variable
    /// that the takeover left None. Unity-free, so it is tested without the game.
    /// </summary>
    public static int? ChildPick(int index, int childCount) =>
        index >= 0 && index < childCount && RefillsChildPicks() ? index : null;

    /// <summary>(coop, 0.6 enemies A) The switch of ChildPick. Not inlined: its twin skips it, which gives false
    /// (no child refilled, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool RefillsChildPicks() => true;

    private static bool IsFlySpike(string entity) => entity is "Song Automaton Fly Spike" or "Song Automaton Fly Spike BG";

    /// <summary>(coop, 0.5 enemies A) The switch of FreesFlySpikePoints and DestinationFrom.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesOverFlySpikes() => true;

    /// <summary>(coop, 0.5 enemies A) An object's name without its copies' "(Clone)" and the room's " (n)" number.
    /// </summary>
    public static string BaseName(string name) =>
        System.Text.RegularExpressions.Regex.Replace(name.Replace("(Clone)", ""), @" \(\d+\)", "").Trim();

    /// <summary>(coop, 0.4) The switch of InitsLikeDeparents.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DetachesNodePoints() => true;

    /// <summary>
    /// (coop, 0.4) The frame a taken-over original's play-once clip plays from: its start where the taken-over state
    /// waits on the clip's events; else the copy's own frame while the copy still plays it, or the last frame (as
    /// before). A Fields Flyer's Call Antic and Call Rise move on at frame events of its Call clip (Call Rise at frame
    /// 3; CoopQA calllog). The runner's game stops running the room as its hero leaves, so its flyer is held mid-call,
    /// while the copy plays on: past frame 3, or to the clip's end (probe_takeover_fly: the original in Call Rise, its
    /// clip ended at frame 7). From the copy's frame or the last frame no event came and it stood still in that state
    /// (Bone_East_24, the takeover pass, 3 of 6 runs and 2 of 10 repeats; the control 0 of 3). From the start, an event
    /// can come early (a flyer held in Call Rise moves on at Call Antic's event), not never.
    /// </summary>
    public static int PlayOnFrame(bool copyPlaying, int copyFrame, int frames, bool waitsOnEvents) =>
        waitsOnEvents ? 0 : copyPlaying ? System.Math.Min(copyFrame, frames - 1) : frames - 1;

    /// <summary>
    /// (0.7 sounds A, NOTES 2080) Whether a taken-over original's clip plays from a frame (PlayOnFrame) rather than as
    /// LateUpdateAnimation plays it: a play-once clip, as before, and a loop-section clip in a state that waits on the
    /// clip's events. The Conchflies' Driller A moves on from Air Antic1 D at Drill Antic's frame event, which comes
    /// before the clip's loop section; taken over while its copy played in the loop, it was started at the loop's start
    /// and stood there for good (fix-p1-31, p1-43, p2-46; probe_clip_takeover: copy and original "Drill Antic
    /// (LoopSection, frame 16 to 20)", left at frame 16). shortcut: a looping clip (Loop) is left as it was, since no
    /// taken-over state is known to wait on one; extend this if a room shows one.
    /// </summary>
    public static bool PlaysFromFrame(bool playOnce, bool loopSection, bool waitsOnEvents) =>
        playOnce || loopSection && waitsOnEvents;

    /// <summary>(0.7 sounds A, NOTES 2080) Not inlined: director_takeover+clip's twin skips it, which gives false
    /// (a loop-section clip started at its loop's start, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LoopSectionsFromStart() => true;

    /// <summary>
    /// (0.7 sounds A, NOTES 2146) Whether a Tk2dPlayAnimationWithEvents on a taken-over original replays its clip from
    /// frame 0: the clip it asks for is the one the takeover started (marked), still playing. tk2d's Play does not
    /// restart a clip already playing, so a state that waits on that clip's events would never see one before its loop:
    /// the Conchflies' Driller A, taken over in Stomp Aim (no clip of its own) with its copy's Drill Antic started in its
    /// loop, stood in Air Antic1 D for good (a test PC's print runs 32 and 62; probe_stomp_clip). The game alone always
    /// enters Air Antic1 D with another clip playing (Fly, SpitToFly, ShootEmerge or Sing: probe_driller_graph).
    /// </summary>
    public static bool ReplaysTakenClip(string? marked, string? playing, bool isPlaying, string? asked) =>
        marked != null && isPlaying && playing == marked && asked == marked && ReplaysTakenClips();

    /// <summary>(0.7 sounds A) Not inlined: director_takeover+replay's twin skips it, which gives false (tk2d's Play
    /// alone).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ReplaysTakenClips() => true;

    /// <summary>
    /// (coop, 0.7.3) A state can run an inner script (RunFSM) whose step plays a clip and waits for its end
    /// (Tk2dPlayAnimationWait). The takeover then set the copy's clip over it, so that end never came: Bay_Ship_06's Cannon
    /// and Hookshot, taken over as they climbed out of their hammocks (Messhall Enter's Enter Antic), stood there for good,
    /// with no hurt box, and the wave never ended. Not inlined: takeover_inner's twin skips it, which gives false.
    /// shortcut: that one action only; add Tk2dPlayAnimationWithEvents if an inner script is seen waiting on one.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ReplaysInnerClips() => true;

    /// <summary>(coop, 0.4) Not inlined: takeover_rooms' twin skips it, which gives false (PlayOnFrame not used).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlaysOnFromCopy() => true;

    /// <summary>
    /// (0.4) Not inlined: takeover_rooms' twin skips it, which gives false (the init states run after the original is
    /// moved to the copy's place, as before; Entity.MakeHost).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool InitsAtSpawn() => true;

    /// <summary>
    /// (coop, 0.7.1 looks) Whether a find (FindChild, FindNamedChild, GetChild, FindAlertRange) that finds nothing while
    /// a takeover runs an original's init states leaves the live object its variable holds. An arena's wave enemy runs
    /// its own Init until this game knows the room's runner (NativeStartup.KeepsRunning): a Bone Hunter Throw's finds its
    /// Guard Range under itself and sets it free. The takeover's replay found none there and emptied the variable, so once
    /// dug in (Ambush Ready) it never came out again (Bone_East_25, the arena pass's "lead rejoins", 2026-12-23).
    /// </summary>
    public static bool KeepsHeld(bool takeover, bool held, bool found) => takeover && held && !found && KeepsFreed();

    /// <summary>(coop, 0.7.1 looks) The switch of KeepsHeld. Not inlined: its twin skips it, which gives false (the
    /// variable emptied, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsFreed() => true;

    /// <summary>
    /// (coop, 0.4) Whether a taken-over original is drawn: as its copy was. The copy followed the runner's renderer
    /// updates, while the original ran the init states (EntityInitializer), which can hide it: a Bone Hunter Child's
    /// Dormant turns its mesh renderer off, and taken over in Enter Fall (past Jump In, its renderer-on) it acted and hurt
    /// for 18 s undrawn in both games (Ant_08, the arena pass's "lead rejoins"; probe_child_takeover, 2026-11-20).
    /// </summary>
    public static bool Drawn(bool copyDrawn, bool originalDrawn) => DrawsAsCopy() ? copyDrawn : originalDrawn;

    /// <summary>(coop, 0.4) Not inlined: takeover_child's twin skips it, which gives false (Drawn not used).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsAsCopy() => true;

    /// <summary>
    /// (coop, 0.7 sounds B, NOTES 2153) The original's children (their paths under it, each active or not) as its copy
    /// has them at the takeover: for each, the copy's same-path child's active state when it differs, else null (no such
    /// child on the copy, or already alike). The copy follows the scene host's children, and the hidden original's were
    /// left as the room's start or its own init states set them: the corrected takeover pass (TC1, 19 boss rows) read 10
    /// children stale against the lead with the copy alike, among them Moss Mother's Terrain Block off and her Cocoon on,
    /// and Moorwing's idle hurt box off. Paired by path as DamagePairs pairs hurt boxes.
    /// </summary>
    public static bool?[] ChildrenFromCopy(string[] original, bool[] originalActive, string[] copy, bool[] copyActive) =>
        Set(DamagePairs.Align(original, copy), originalActive, copyActive);

    private static bool?[] Set(int[] pairs, bool[] originalActive, bool[] copyActive) {
        var to = new bool?[pairs.Length];
        for (var i = 0; i < pairs.Length; i++) {
            if (pairs[i] >= 0 && copyActive[pairs[i]] != originalActive[i]) to[i] = copyActive[pairs[i]];
        }

        return to;
    }

    /// <summary>(coop, 0.7 sounds B) Not inlined: takeover_children's twin skips it, which gives false (the original's
    /// children left as they were, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesCopysChildren() => true;

    /// <summary>
    /// (coop, 0.7 sounds B, the project on Hits' hold) What a copy's child counts as at the takeover: a box whose
    /// shown state is held apart from the scene host's last (SwitchOnWait's wait for a replay keeps a switched-on box
    /// off up to HoldS; ShortBox keeps a short box on past its off for a physics step) counts as the scene host's state,
    /// as the hold's own fallback would apply it. Taken as shown, the original's box stayed off for the rest of an
    /// attack whose switch-on came in an earlier state: MakeHost re-enters only the current state, and drops the wait.
    /// </summary>
    public static bool CopyShows(bool active, bool? leadsHeld) =>
        leadsHeld is { } lead && TakesHeldBoxesAsLeads() ? lead : active;

    /// <summary>(coop, 0.7 sounds B) Not inlined: a twin skips it, which gives false (a held box taken as shown).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesHeldBoxesAsLeads() => true;

    /// <summary>
    /// (coop, 0.7.1 hits, K5) The state a Slab Jailer taken over while it holds a caught player goes to, or null when it
    /// holds none. Its Control's stomp catches the hero of the game that runs it, and every state from Catch Start to
    /// Start Caged Sequence acts on "Hero": entered in the game that takes over as the caught player's leaves, it
    /// carried off that game's own hero, never caught (Bone_East_04c, probe_jailer_capture, both in Slab_03). Stomp Land
    /// is where a stomp that caught nobody goes: it puts the gravity and the idle box back, then Recover and Idle.
    /// Told by the FSM's own states, so any enemy with this catch is covered (Bone_East_04c, Greymoor_05, Shadow_21).
    /// (0.7.3) A Clam Goomba holding a player too: each of its hold's states puts "Hero" in its mouth or hurts it. It goes on
    /// to its Spit Anim, the first that acts on no hero (Bay_Cave_05, Bay_Island_Clam).
    /// (0.7.4) A Gloomfly holding a player too: it goes on to Follow (Abyss_02, 02b, 05, 13); BossRule's FlyGrabs puts it back
    /// in the hold when the game that takes over is the held player's, or the held player is still in the room.
    /// (0.7.4) A Swamp Barnacle holding a player too: it draws its tendril back (the Putrified Ducts).
    /// shortcut: the states after Is Cursed?'s TRUE (a cursed hero kills the Jailer) are left as they were.
    /// </summary>
    public static string? AfterCatch(string state, Func<string, bool> hasState) =>
        CatchStates.Contains(state) && hasState("Start Caged Sequence") && hasState("Stomp Land") && LetsCatchGo()
            ? "Stomp Land"
            : state is "Grab Start" or "Grabbed" or "Chomp" or "Throw Hero" && hasState("Throw Hero If Grabbed") && LetsCatchGo()
                ? "Spit Anim"
                : FlyHoldStates.Contains(state) && IsGloomfly(hasState) && LetsCatchGo() ? "Follow"
                : BarnacleHoldStates.Contains(state) && hasState("Suck Up") && hasState("Reset Tendril") && LetsCatchGo()
                    ? "Reset Tendril" : null;

    /// <summary>
    /// (0.7.4) Whether an enemy's end went on with the player who ran it, so that it does not wake in the game that takes
    /// its room over: the Widow in To Memory Scene, which loads her memory. Woken there she took this game's player in by
    /// herself: one dead at that moment never came back (widow_memory), one not following was left in the memory alone
    /// (NOTES 322's fault, seen again with BossRule's memory follow off). A living player goes in by that follow before
    /// the room changes hands. Her win and the Needolin were given three states earlier. At an earlier state she wakes and
    /// goes on: her runner dropped out in the bind.
    /// </summary>
    public static bool WentWithItsRunner(EntityType type, string? state) =>
        type == EntityType.Widow && state == "To Memory Scene" && LeavesEndToRunner();

    /// <summary>Not inlined: widow_memory's twin "left" skips it, which gives false (she wakes and loads the memory).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool LeavesEndToRunner() => true;

    private static readonly HashSet<string> BarnacleHoldStates = [
        "Grab Start", "Capture Hero", "Open Maw", "Suck Start", "Check Weight", "Suck Up", "Struggle", "Escape", "Grab",
        "Muffle Music?", "Chew Start", "Chewing", "Chew Damage", "Do Struggle", "Unmuffle Music?", "Unmuffle Music? 2",
        "Kill Hornet", "Throw Hero"
    ];

    /// <summary>
    /// (coop, 0.7.1 hits) Whether a copy's FSM runs a Slab Jailer's catch by itself, in the game of the player his stomp
    /// caught (BossRule.JailerCatches), told by the FSM's own Start Caged Sequence, as AfterCatch: "Pause", "Wipe" and
    /// "Caught" are other enemies' names too. The scene host's clips and steps for that copy are then left out: its Jailer shows the same catch a delay later, and each clip and sound would play twice, the clips
    /// over the ones the catch waits for.
    /// (0.7.4) A Gloomfly's hold too (BossRule.FlyGrabs). Only an FSM that is on is asked: a copy's is off otherwise.
    /// </summary>
    public static bool RunsOwnCatch(string? state, Func<string, bool> hasState) => state != null &&
        (CatchStates.Contains(state) && hasState("Start Caged Sequence") || FlyHoldStates.Contains(state) && IsGloomfly(hasState));

    private static bool IsGloomfly(Func<string, bool> hasState) => hasState("Capture Rise") && hasState("Do Struggle");

    private static readonly HashSet<string> FlyHoldStates = [
        "Grab Start", "Set Facing", "Capture", "Check Weight", "Capture Rise", "Capture Float", "Struggle F", "Struggle D",
        "Struggle U", "Struggle L", "Struggle R", "Do Struggle", "Chomp", "Deal Damage To Hero", "Chomp End"
    ];

    private static readonly HashSet<string> CatchStates = [
        "Catch Start", "Catch Land", "Catch Recover", "Catch Recover 2", "Caught", "Rune Flash 1", "Rune Flash 2",
        "Rune Flashing", "Rune Explode", "Capture Flash", "Wipe", "Audio Cut", "Is Cursed?", "Pause",
        "Record if Challenge Heard", "Start Caged Sequence"
    ];

    /// <summary>(coop, 0.7.1 hits, K5) The health of a Jailer let go: its Rune Flashing adds 9999 so nothing kills it
    /// while it carries its player off.</summary>
    public static int HealthAfterCatch(int hp) => hp > CatchHealth ? hp - CatchHealth : hp;

    private const int CatchHealth = 9999;

    /// <summary>(coop, 0.7.1 hits, K5) The switch of AfterCatch. Not inlined: jailer_catch's twin skips it, which gives
    /// false (the catch goes on with the taking game's own hero, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LetsCatchGo() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) Whether an FSM the last scene host never sent a state for starts over at a takeover: its own
    /// saved state is its start state or an Init. A player whose game loaded a boss scene while the scene host's was
    /// still loading saved Init, cut off as its original was hidden; when that scene host left, Init was entered on the
    /// hidden original, whose stopped FSM drops its own FINISHED, so Moorwing never began until the room was left.
    /// </summary>
    public static bool StartsOver(string state, string startState) =>
        (state == startState || state.StartsWith("Init", StringComparison.OrdinalIgnoreCase)) && StartsUnsentOver();

    /// <summary>(coop, 0.7.1 hits) The switch of StartsOver. Not inlined: boss_ready's twin skips it, which gives false
    /// (the saved Init is entered while hidden, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartsUnsentOver() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) Whether an original is switched on at a takeover: as its copy was, or as its own scene had it
    /// when no scene host ever sent its active state (its boss scene was never loaded in that game). Such a copy is on or
    /// off by chance: off when it registered before this game knew its role (Moorwing's scene stayed off for good, 7 of 8
    /// at lag 50), else on, Hang_04's later waves with it (27 enemies for 9).
    /// </summary>
    public static bool ActiveAtTakeover(bool copy, bool own, bool unknown) => unknown && KnowsOwnActive() ? own : copy;

    /// <summary>(coop, 0.7.1 hits) The switch of ActiveAtTakeover. Not inlined: a check's twin skips it, which gives
    /// false (as the copy was, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KnowsOwnActive() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) Whether an original is switched on at a takeover as its own scene has it, because its parent is
    /// off in this game: a scene host sends an unparented copy's activeInHierarchy, so the copy shows only that the parent
    /// is off. As its copy, it stays off once the parent comes on: Song_27's Second Sentinel woke her Enemy Group with its
    /// three pilgrims off, and she left (NOTES 3099). Only a copy that was off: one that was on keeps today's rule (the
    /// project's ruling). A copy that keeps its parent sends its own state; battle waves are left to BattleWave.
    /// </summary>
    public static bool OwnUnderOffParent(bool copy, bool parentOff, bool hasParent, bool inWave) =>
        !copy && parentOff && !hasParent && !inWave && KeepsOwnUnderOffParent();

    /// <summary>(coop, 0.7.1 hits) The switch of OwnUnderOffParent. Not inlined: boss_ready's twin skips it, which gives
    /// false (as the copy was, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsOwnUnderOffParent() => true;

    /// <summary>
    /// (coop, 0.7.3) Whether the game that takes a room over tells the others that an enemy is off: its copy was on, but
    /// the original stays off under a parent that is off here. The change was never sent before, since it came with the
    /// takeover. The Pirate Captain's room loads again after his crest while the other player is still in it: the server
    /// kept him on from the fight before, and he stood there for the player who came back second (NOTES 3727). One that
    /// keeps its parent sends its own state; battle waves are left to BattleWave.
    /// </summary>
    public static bool TellsOff(bool copy, bool on, bool hasParent, bool inWave) =>
        copy && !on && !hasParent && !inWave;

    /// <summary>
    /// (coop, 0.7.1 hits) The index of the route point nearest (x, y), or null when there is none: an Aspid Collector's
    /// Next Point at a takeover. Its Get Next Point picks it from Route Points (ArrayGetNext) and its Travel To chases it.
    /// The takeover carries no object variable, so taken over in Travel To it had none. Before 0.7 an empty target field
    /// was the hero and it chased the hero; since TargetVariables.KeepsBoundEmpty it stood still in mid-air (the takeover
    /// pass, 5 rooms, 3 of 3; NOTES 3140). Its Current Index does not carry either (5 in the host's game, 0 after), so the
    /// nearest point, from which its own route goes on. Unity-free, so it is tested without the game.
    /// </summary>
    public static int? NearestPoint(IReadOnlyList<(float x, float y)?> points, float x, float y) {
        int? best = null;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < points.Count; i++) {
            if (points[i] is not { } p) continue;
            var d = (p.x - x) * (p.x - x) + (p.y - y) * (p.y - y);
            if (d < bestDistance) {
                bestDistance = d;
                best = i;
            }
        }

        return FindsRoutePoints() ? best : null;
    }

    /// <summary>(coop, 0.7.1 hits) The FSM whose Next Point NearestPoint fills: an Aspid Collector's Control.</summary>
    public static bool FindsRoutePoint(string fsm, string entity) => fsm == "Control" && entity == "Aspid Collector";

    /// <summary>(coop, 0.7.1 hits) The switch of NearestPoint. Not inlined: a --skip of it in the enemy takeover pass
    /// gives null (Next Point left empty, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FindsRoutePoints() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) Whether a takeover makes this FSM's Home Marker: a Swamp Mosquito's Control, whose Start at
    /// Node? makes it (CreateEmptyObject at itself, where it begins) and whose Idle Dart keeps near it. Taken over with
    /// none, it drifted one way, 13 to 16 units in 15 s, and died on its own or fell (Shadow_19, the takeover pass; NOTES
    /// 3140).
    /// </summary>
    public static bool MakesHome(string fsm, string entity) => fsm == "Control" && entity == "Swamp Mosquito" && MakesHomes();

    /// <summary>
    /// (coop, 0.7.1 hits) Whether a takeover finds this FSM's Scrollkeeper and Scrollkeeper Point: a Lightbearer's
    /// Control. The Scrollkeeper that makes it sets both (its Patrol Start, Reading Buddy or Grabbing Buddy: itself and
    /// its Follow Point Read or Grab) and keeps it as its own Lightbearer. Taken over with neither, it hung dead still
    /// beside its keeper, could not follow it and could not wake it (Library_01, probe_fall_takeover; NOTES 3140). Entity
    /// .MakeHost gives it the nearest follow point of the room's Scrollkeepers (NearestPoint) and that keeper.
    /// </summary>
    public static bool FindsKeeper(string fsm, string entity) => fsm == "Control" && entity == "Lightbearer" && FindsKeepers();

    /// <summary>(coop, 0.7.1 hits) The switch of FindsKeeper. Not inlined: a --skip of it gives false (no keeper, as
    /// before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FindsKeepers() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) Whether an object a CreateObject makes while a takeover enters the states the scene host's game
    /// had is reported as a spawn once the original is this game's own. MakeHost enters each state with all its actions
    /// while the entity is still controlled, and a controlled entity's actions report nothing: Song_03's Song Reed,
    /// entered in Wait, made a new Song Handmaiden there that no other game ever got, and on its next call that one
    /// flew and slashed in this game alone while the other games' copy of the old one stayed parked
    /// (probe_handmaiden_call; NOTES 3141). Reported, it goes to the other games as any spawn of its kind does
    /// (EntityManager.OnGameObjectSpawned); an object of no spawn kind stays this game's own, as before.
    /// </summary>
    public static bool ReportsSpawnAtTakeover(bool takingOver, bool created) => takingOver && created && ReportsTakeoverSpawns();

    /// <summary>(coop, 0.7.1 hits) The switch of ReportsSpawnAtTakeover. Not inlined: a --skip of it gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ReportsTakeoverSpawns() => true;

    /// <summary>What a takeover does with the flies a Gloomfly Cocoon's Init has just made here.</summary>
    public enum CocoonFlies { NotOne, Report, Remove }

    /// <summary>
    /// (coop, 0.7.1 looks) A takeover runs a cocoon's Init again, which makes its flies anew, switched off. One still
    /// closed lets those out when it breaks, so they are reported as this game's spawns; one already broken let its flies
    /// out in the last runner's game, where they are enemies of their own, so the new ones go: entering Break would switch
    /// them on beside those (gloomfly_hatch).
    /// </summary>
    public static CocoonFlies FliesOf(string fsmName, string name, string state) =>
        fsmName != "Control" || !name.StartsWith("Gloomfly Cocoon") || !SettlesCocoons() ? CocoonFlies.NotOne
        : state == "Break" ? CocoonFlies.Remove : CocoonFlies.Report;

    /// <summary>(coop, 0.7.1 looks) The switch of FliesOf. Not inlined: gloomfly_hatch's twin skips it, which gives
    /// false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SettlesCocoons() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) A Swamp Mosquito's home: where it began, or its Spawn Point when it began parked left of the
    /// room (its Start at Node? tests x below 0, and its Node Check moves it and its Home Marker to the node's point).
    /// Homed at the parking place it flew off that way and died on spikes (Shadow_19, Shadow_09). A Spawn Point still at
    /// (0, 0) is no node yet.
    /// </summary>
    public static (float x, float y) HomeOf((float x, float y) began, (float x, float y) spawnPoint) =>
        began.x < 0 && spawnPoint != (0, 0) ? spawnPoint : began;

    /// <summary>(coop, 0.7.1 hits) The switch of MakesHome. Not inlined: a --skip of it gives false (no Home Marker, as
    /// before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool MakesHomes() => true;

    /// <summary>
    /// (coop, 0.7.1 looks) What fills an empty Current Target at a takeover, which carries no object variable: "Custom
    /// Target" (this game's own, as the scene has it: Song_08's Song Reed holds the merchant) or "Hero", whichever the
    /// FSM itself would copy into it; null for an FSM that copies neither (a Target Cursor finds its own). It was set
    /// once, as the enemy began, so a taken-over Song Pilgrim's Combo? threw and its jump slash never came again.
    /// </summary>
    /// <param name="sources">The variables the FSM's own SetGameObject actions copy into Current Target.</param>
    /// <param name="hasCustom">Whether its Custom Target holds an object.</param>
    public static string? TargetFrom(IReadOnlyCollection<string> sources, bool hasCustom) =>
        !FillsTargets() ? null
        : hasCustom && sources.Contains("Custom Target") ? "Custom Target"
        : sources.Contains("Hero") ? "Hero" : null;

    /// <summary>
    /// (coop, 0.7.4) Whether a takeover gives Garmond the hero as his Target: his spar's Setup 1 does so once, in the game
    /// that ran him then. Taken over he held his resting place (Start Range) instead and struck there, wherever the player
    /// stood. Not where he helps against enemies (Hero Battle off), nor on his walk back to that place.
    /// </summary>
    public static bool SparsHero(string fsm, string entity, bool heroBattle, string state) =>
        fsm == "Control" && entity == "Garmond Fighter" && heroBattle && state != "Cit WalkTo";

    /// <summary>(coop, 0.7.1 looks) The switch of TargetFrom. Not inlined: takeover_rooms+target skips it, which gives
    /// false (the target left empty, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FillsTargets() => true;

    /// <summary>
    /// (coop, 0.7.1 looks) Whether a takeover gives this FSM its Boss Scene, its parent, again: Signis's (Dock_09) finds
    /// it in his first state, which never ran here, and tells the arena of his death by it. Without it the arena never
    /// heard that he died, so the fight never ended or counted as won, with its gates shut.
    /// </summary>
    public static bool FindsBossScene(string fsm, string entity) =>
        fsm == "Control" && entity == "Dock Guard Thrower" && FindsBossScenes();

    /// <summary>
    /// (coop, 0.7.1 hits) Whether a takeover gives this FSM its Wisp Fireball Master, its parent's child of that name: a
    /// Farmer Wisp's Control finds it in State, after Pause's one-frame wait, which never ran here (known-differences
    /// row 8, items 6 and 7). Each fireball it calls gets its master from it and asks it before each attack, so without
    /// it the fireballs only followed the hero and never attacked.
    /// </summary>
    public static bool FindsFireballMaster(string fsm, string entity) =>
        fsm == "Control" && entity is "Farmer Wisp" or "Farmer Wisp Immolater Variant" && FindsFireballMasters();

    /// <summary>(coop, 0.7.1 hits) The switch of FindsFireballMaster. Not inlined: wisp_master's twin skips it, which
    /// gives false (the master left empty, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FindsFireballMasters() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) Whether a takeover gives this FSM its Self, Waist and Golem: the Fourth Chorus's head finds
    /// them in State 1, its start, which never ran in a game that showed SSMP's copy (known-differences row 9, item 1).
    /// The bomb he takes on his head sends its Take Damage, which hurts Self and stuns Golem: with them empty it
    /// threw, he lost no health and was not stunned (`2026-12-21_031241-pair3`).
    /// </summary>
    public static bool FindsGolem(string fsm, string entity) =>
        fsm == "Receive Explosion Dmg" && entity == "SG_head" && FindsGolems();

    /// <summary>(coop, 0.7.1 hits) The switch of FindsGolem. Not inlined: chorus_bomb's twin skips it, which gives
    /// false (the three left empty, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FindsGolems() => true;

    /// <summary>(coop, 0.7.1 looks) The switch of FindsBossScene. Not inlined: a twin skips it, which gives false (the
    /// Boss Scene left empty, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FindsBossScenes() => true;
}
