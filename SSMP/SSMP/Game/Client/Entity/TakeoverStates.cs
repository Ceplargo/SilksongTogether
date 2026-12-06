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
        SetsCoreWhipSign(state, fsm, entity);

    /// <summary>
    /// (coop, 0.5 enemies A) Whether this state of this FSM (entity: its object's base name, BaseName) runs with the
    /// init states, after "deparents": a Song Automaton Fly Spike's Control waits a frame in Init (NextFrameEvent) and
    /// goes to Deparent, whose SetParents set its Patrol Point and Start Point free where it stands. The hidden original
    /// never ran it, so taken over its points were still its children and moved with it: it stood still in To Patrol V
    /// or flew off at its own child (Cog_08, the Act 2 takeover pass 2 of 2, the host-stays control 2 of 2 passing;
    /// probe_takeover_fly). The Fly Spike's Control only: the Song Handmaiden's Silk Suck, the Fly Spike BG's Control and
    /// Cradle_03's hands have a Deparent too. Not inlined: its twin skips TakesOverFlySpikes, which gives false.
    /// </summary>
    public static bool FreesFlySpikePoints(string state, string fsm, string entity) => state == "deparent" && fsm == "Control" && entity == "Song Automaton Fly Spike" && TakesOverFlySpikes();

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
    /// (6), 2 of 2 with the points freed; probe_takeover_fly). The Fly Spike's Control only.
    /// </summary>
    public static string? DestinationFrom(string fsm, string entity, bool returning) =>
        fsm == "Control" && entity == "Song Automaton Fly Spike" && TakesOverFlySpikes()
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
    /// (coop, 0.4) Whether a taken-over original is drawn: as its copy was. The copy followed the runner's renderer
    /// updates, while the original ran the init states (EntityInitializer), which can hide it: a Bone Hunter Child's
    /// Dormant turns its mesh renderer off, and taken over in Enter Fall (past Jump In, its renderer-on) it acted and hurt
    /// for 18 s undrawn in both games (Ant_08, the arena pass's "lead rejoins"; probe_child_takeover, 2026-11-20).
    /// </summary>
    public static bool Drawn(bool copyDrawn, bool originalDrawn) => DrawsAsCopy() ? copyDrawn : originalDrawn;

    /// <summary>(coop, 0.4) Not inlined: takeover_child's twin skips it, which gives false (Drawn not used).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DrawsAsCopy() => true;
}
