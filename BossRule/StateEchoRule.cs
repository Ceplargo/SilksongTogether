using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7 sounds B, Tasks 5b, 5c and 5d) A room FSM's state that runs in one game only, played in the others as an echo
/// (<see cref="StateEcho"/>). The game whose FSM enters it sends it; another game in the room plays it when its own FSM
/// still waits where the sender's was. Two kinds:
/// - State: the other game's FSM goes into that state and runs on by itself, with the actions that give, save, hold a
/// hero or start a talk or a fight left off, and its turns to this game's own hero (<see cref="LeavesOff"/>). The Green Prince's talk ends in Tele Out in the
/// talker's game only, and the other game's prince stood on through the Clover Dancers' fight (NOTES 1029); a sleeping
/// flea woken by one player flew off on that player's screen only (NOTES 714, 1034), its Call Out FSM going Rescue 1 to
/// End there while the other game's stayed in Sleeping (probe_flea_sleeping).
/// - Face: the other game's object turns the way the sender's faced. A woken flea turns to its waker's hero in Rescue 1
/// and leaves the way it faces, so each game's flew off to its own hero's side (the host's to (35.5, 160.2), the
/// friend's to (15.5, 160.2), run 2026-12-06_201421-pair2); its Leave Antic turns the echoed flea the waker's way.
/// - Sounds: the other game plays only that state's sounds. The Conchflies' director (Boss Scene's Boss AI) runs in the
/// scene host's game alone: its Double V, Double H, H Then V and V Then H each command the Drillers (SSMP's copies in the
/// other games) and play driller_boss_misc_scream, which the other games never heard (Coral_11, 2 to 6 of 7 per run).
/// A spa's healing (Spa Region's Heal HP) runs for its own game's hero alone: its Do Effect? plays focus_ready each tick
/// that healed, which the other player never heard (NOTES 2881). The same state moves the spa's burst to its own game's
/// hero, plays it and flashes that hero: a Sounds echo with a Burst shows those at the sender's hero too (NOTES 3120).
/// The Fourth Chorus's floor (Bone_East_08's Lava Plats) is a State echo too: each Song Golem Floor's Control FSM bobs and
/// plays lavaplatform_land on a hero (layer 9) collision, so each game's floor did it for its own hero only.
/// - Lead: the scene host's game decides. Each game's Conch Projectile (the Conchflies') bounces on its own physics and
/// plays its ricochet in an Impact state and its break in Break SFX, so the games heard different counts (NOTES 1449).
/// Only the scene host's game sends them, with the object's place; the other games play them there and their own
/// copies' entries are silent, but for a break on their own hero (DEALT DAMAGE), which no other game saw.
/// - HostState: a State echo the scene host's game alone sends. The golem breaks a Fourth Chorus platform by sending it
/// PLAT BREAK (Beastfly Target Unset, then Break); under lag his copy's first slam broke none in the other game, which
/// kept platforms (2) and (3) whole for 11 s (run 2026-12-07_015448-sweep-pair2).
/// Her final phase breaks her outer two floors for the fight (Break Away Antic, Break Away) and her stun or death
/// reforms a broken one at once (Quick Reform), each sent in a way that reached no floor in the other games (NOTES 2127).
/// Her death ends her room's updrafts (UPDRAFTS END to each Updraft Region's Control: Force Exit, Deactivate, Inactive),
/// a global event no copy passes: the other game's regions stayed Active, wind on, in both orders (NOTES 2132).
/// - HostOnly: a state whose sends run in the scene host's game alone, and nothing is echoed (what it sets off has
/// echoes of its own). The golem's Break Floor sends PLAT BREAK to his two chosen platforms and BOB to the whole floor;
/// the other games' golem is SSMP's copy, which replays them with its own targets, and the following game's bobbed (2)
/// and (3) in the frame the scene host's break of them arrived (2 of 11 runs, NOTES 1451); the copy's replays are not
/// played (StateEcho.AppliedPrefix), and the platforms' HostState break and State bob echoes carry the scene host's.
/// His Swipe L and R are HostOnly too, and each platform's Swipe Dust a State echo: the copy's replayed SWIPE BOB fired
/// in the frames the scene host's Bob echo came, and a platform in Bob takes none, so the other games never showed the
/// floor's Swipe Fx (10 to 13 per row, every order; run 2026-12-07_203746-sweep-pair3).
/// - Scene: a scene one player sets off, its states followed one by one: the other game plays each state's sounds, shakes,
/// dust and fades in their order and with their waits, and none of what holds a hero, gives or saves (SceneActs). The
/// Architect's melody (Cog_09) and the Conductor's (Hang_12) were heard in the doer's game alone (NOTES 925, 927). It ends
/// with the doer's, or at once when the doer leaves the room or the game (Last: the states that quiet it).
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class StateEchoRule {
    public enum Kind {
        State,
        Sounds,
        Face,
        Lead,
        HostState,
        HostOnly,
        Scene
    }

    /// <summary>An FSM (by its object's name) whose states are echoed, the states sent, the states ("A|B") the other
    /// game's FSM must still be in to play one, and how it plays. Each echo carries the sender's facing. Plays: the FSM's
    /// bool without which the state plays nothing, so it is not sent; and while it is false in the other game, that
    /// game's FSM plays nothing of its own, so the echo plays there in any state. Last: the states that quiet a Scene, the
    /// last of them its end. Burst: the FSM's game object variable holding a particle burst the state plays at this
    /// game's hero; a Sounds echo plays a copy of it at the sender's hero and flashes that hero (ShowsBurst). Hush: the
    /// event this game's own FSM's random waits send, left off while another game's Scene of it plays here (Hushes). Acts:
    /// the action types a Scene of it plays beyond SceneActs' own (the Moss Druid's clips and brew).</summary>
    public sealed record Echo(string Object, string Fsm, string[] States, string Waiting, Kind Kind, string? Plays = null,
        string[]? Last = null, string? Burst = null, string? Hush = null, string[]? Acts = null,
        bool Late = false);

    /// <summary>
    /// (0.7.1 World, a report of 2026-11-10) The Moss Druid
    /// (Mosstown_02c's Moss Creep NPC): her Conversation Control runs in the talker's game alone, so the other game's
    /// Druid stood in Idle through a talk (no TurnToTalk, no TurnToIdle; probe_druid_talk, 0 clips there) and through her
    /// brew (Reward 1 to 4, Give Reward: her stir, the Burst with its shake, flash and blast, her turn back to talk). Her
    /// own clips (Tk2dPlayAnimationWithEvents on her; her Tk2dPlayAnimation and Tk2dPlayAnimationWait move the talker's
    /// hero and are never played), her particles, her scene voices and sounds, her mutter's mix and the camera's BigShake.
    /// </summary>
    private static readonly string[] DruidActs = ["Tk2dPlayAnimationWithEvents", "PlayRandomAudioClipTable",
        "AudioPlayRandomVoiceFromTable", "PlayParticleEmitterChildren", "StopParticleEmittersInChildren", "SendEventByName",
        "ScreenFlash", "ActivateGameObject"];

    private static readonly string[] DruidEvents = ["MIX STOP", "MIX START", "MIX FAST", "BigShake"];

    /// <summary>The golem's swipes, HostOnly, and his platforms' Swipe Dust, a State echo (their twin's switch).</summary>
    private static readonly Echo Swipes = new("song_golem", "Control", ["Swipe L", "Swipe R"], "", Kind.HostOnly);
    private static readonly Echo SwipeDust = new("Song Golem Floor", "Control", ["Swipe Dust"], "Idle|Step", Kind.State);

    /// <summary>(0.7.1 sounds B, NOTES 3111) The Clover Dancers' arena flashes (weaver_servitor_rune_flash) and shakes as each
    /// Dive Pattern state picks its dives, again on a RETRY of the same set: each game's own arena did at its own picks.
    /// The picks are held in the other games and the dives followed (StagePicks); the Cogwork arena's states play none.</summary>
    private static readonly Echo DiveFlash = new("Dancer Control", "Control", ["Dive Pattern", "Dive Pattern 2", "Dive Pattern 3"],
        "", Kind.Lead);

    /// <summary>(0.7.1 sounds B, NOTES 3111) The Green Prince's talk ends in Dialogue End (Encountered Start, met before),
    /// which sends BG CLOSE to the Boss Scene and shuts Battle Gate Clover, then goes on to Tele Out. It ran in the talker's
    /// game only: the other game's gate stayed Opened through the Clover Dancers' fight. Played there, it shuts that
    /// game's gate and runs on to Tele Out itself (its talk's end and TENSION END left off).</summary>
    private static readonly Echo PrinceCloses = new("Green Prince Boss NPC", "Dialogue", ["Dialogue End", "Encountered Start"],
        "Wait for Enter", Kind.State);

    /// <summary>(0.7.1 sounds B, NOTES 3221) The Flower Queen's opening (Shellwood_11b_Memory's Boss Scene): each game's waits
    /// in Enter 2 until its own hero tries the way out, taunts or plays the Needolin, then Scream breaks the floor over her
    /// and shuts the roof. One player could be left on the whole floor over the fight, or, the friend first, shut in below
    /// with no boss. The first game's Scream starts the others'; no other room's Boss Scene has these states.</summary>
    private static readonly Echo Opening = new("Boss Scene", "Control", ["Scream"], "Enter 1|Enter 2", Kind.State, Late: true);

    private static readonly string[] ConchHits =
        ["Floor Impact", "Wall Impact L", "Wall Impact R", "Roof Impact", "Break SFX", "Break"];

    public static readonly Echo[] Echoes = [
        new("Green Prince Boss NPC", "Dialogue", ["Tele Out"], "Wait for Enter", Kind.State),
        PrinceCloses,
        Opening,
        new("Flea Rescue Sleeping", "Call Out", ["Rescue 1"], "Sleeping", Kind.State),
        new("Flea Rescue Sleeping", "Call Out", ["Leave Antic"], "Rescue 2|Leave Antic", Kind.Face),
        // (0.7 sounds A, the easy ones) Hang_09's crafting table: the crafter's goes End to Gone, the other game's stayed
        // out in Idle until the room loaded again (probe_craft_pickup, NOTES 718); Gone only hides its two objects
        new("Craft Pickup", "FSM", ["Gone"], "Idle", Kind.State),
        new("Boss Scene", "Boss AI", ["Double V", "Double H", "H Then V", "V Then H"], "Dormant", Kind.Sounds),
        // (0.7.1, NOTES 2881) the spas: Room_Caravan_Spa, Song_10 (two) and Belltown_Room_Spare
        new("Spa Region", "Heal HP", ["Do Effect?"], "Idle", Kind.Sounds, "Do Effect", Burst: "Spa Heal HP Burst"),
        // (0.7.1, NOTES 2881) the two melodies
        new("puzzle cylinders", "Cylinder States",
            ["Start Lock", "Singing", "Singing End 2", "Needolin Play", "Needolin Cancel", "Needolin End", "Singing 2",
                "BG Choir On", "Singing End", "BG Choir Off"],
            "Wait For Notify|Set Complete|Just Complete|Pressure Plate Raise|Has Melody|Has Melody Idle", Kind.Scene,
            Last: ["Singing End", "BG Choir Off"]),
        // Start Playing End is in the template Run Melody Play Prompted runs (a RunFSM), where his song stops.
        // (0.7.1 looks) The talk's states begin it, and the other game's Conductor does not cough while it plays: his
        // Idle's WaitRandom sends COUGH every 3 to 7 s, 7 coughs through the doer's talk and song where the doer's has
        // none (2026-12-21_033846-pair2)
        new("Last Conductor NPC", "Dialogue",
            ["Meet Dlg", "Repeat Dlg", "Weaver Dlg", "Run Melody Play Prompted", "Start Playing End", "Give Dlg", "Idle"],
            "Idle|Cough", Kind.Scene, Last: ["Idle"], Hush: "COUGH"),
        new("Song Golem Floor", "Control", ["Bob", "Step"], "Idle|Step", Kind.State),
        new("Song Golem Floor", "Control", ["Beastfly Target Unset"], "Idle|Bob|Step|Swipe Dust|Reform Antic|Reform",
            Kind.HostState),
        // (0.7 hits) her final phase's break of her outer floors (Summon 3's BREAK AWAY, a global transition, then Summon
        // 4's BREAK) and a broken floor's Quick Reform on her stun or death (GOLEM STUN, GOLEM DEATH): sent through her
        // Floor N variables or as register events, which reached no floor in the friend's game (NOTES 2127)
        new("Song Golem Floor", "Control", ["Break Away Antic"],
            "Idle|Bob|Step|Swipe Dust|Break|Reform Antic|Reform|Invincible|Quick Reform|Beastfly Target Unset|" +
            "Beastfly Target Set", Kind.HostState),
        new("Song Golem Floor", "Control", ["Break Away"], "Break Away Antic", Kind.HostState),
        new("Song Golem Floor", "Control", ["Quick Reform"], "Break|Reform Antic|Reform", Kind.HostState),
        // (0.7 hits) her death's UPDRAFTS END (a global transition): the other game's updrafts end too (NOTES 2132)
        new("Updraft Region", "Control", ["Force Exit"], "Init|Active|Enter|Wait For Enter|Exit|Activate", Kind.HostState),
        new("song_golem", "Control", ["Break Floor"], "", Kind.HostOnly),
        Swipes,
        SwipeDust,
        new("Skull King", "Behaviour", ["Double", "Boulder Stomp"], "", Kind.HostOnly),
        new("Conch Projectile", "Control", ConchHits, "", Kind.Lead),
        // (0.7 looks, NOTES 2782) the Coral Conch Shooter Heavy's: the friend's copy, put where the host's is, turned at 9
        // of 30 impacts without touching the wall, so it made no sound, spark or shake
        new("Conch Projectile Heavy", "Control", ConchHits, "", Kind.Lead),
        DiveFlash,
        new("Moss Creep NPC", "Conversation Control",
            ["Turn", "Choice", "Reward 1", "Reward 2", "Reward 3", "Comedown", "Reward 4", "Give Reward", "Comedown 2",
                "Reward F2", "Give Reward F", "Pay Complete", "Reset", "Activate"],
            "Idle|Idle Anim", Kind.Scene, Last: ["Reset", "Activate"], Acts: DruidActs)
    ];

    private static readonly HashSet<string> Fsms = new(Echoes.Select(e => e.Fsm));

    private static readonly HashSet<(string Fsm, string Object)> Pairs = new(Echoes.Select(e => (e.Fsm, e.Object)));

    /// <summary>Whether an FSM of this name has an echo: every state entry asks, so its name is looked up first.</summary>
    public static bool Watches(string fsmName) => Fsms.Contains(fsmName);

    /// <summary>Whether this object's FSM of this name may have an echo: two hash lookups before any scan of the rows
    /// (common FSM names such as FSM and Control pass the first).</summary>
    public static bool Watches(string fsmName, string objectName) =>
        Fsms.Contains(fsmName) && Pairs.Contains((fsmName, Base(objectName)));

    /// <summary>The echo this state is sent for, or null.</summary>
    public static Echo? Of(string objectName, string fsmName, string state) =>
        Echoes.FirstOrDefault(e => e.Fsm == fsmName && e.Object == Base(objectName) && e.States.Contains(state) &&
                                   (e != Swipes && e != SwipeDust || SwipesEchoed()) && (e != DiveFlash || DiveFlashEchoed()) &&
                                   (e != PrinceCloses || PrinceClosesEchoed()) && (e != Opening || OpeningEchoed()));

    /// <summary>The Lead echo of an object's FSM, whatever its state: its copy is kept to play the scene host's impacts.</summary>
    public static Echo? LeadOf(string objectName, string fsmName) =>
        Echoes.FirstOrDefault(e => e.Kind == Kind.Lead && e.Fsm == fsmName && e.Object == Base(objectName));

    // an object's name without a pool's "(Clone)" or a copy's " (n)" (Conch Projectile(Clone), Song Golem Floor (3))
    private static string Base(string name) {
        while (name.EndsWith("(Clone)")) name = name.Substring(0, name.Length - "(Clone)".Length);
        var at = name.EndsWith(")") ? name.LastIndexOf(" (", System.StringComparison.Ordinal) : -1;
        return at > 0 ? name.Substring(0, at) : name;
    }

    /// <summary>Whether this game sends the state it entered: not a state it entered as another game's echo, nor a later
    /// state of an FSM an echo started (its facing is the sender's, sent back it turned the sender's flea), nor one its
    /// object going away led to (PlayMaker's DISABLE: the sender left the room, by a door, a death or the menu), nor one
    /// that plays nothing (plays: its Plays bool).</summary>
    public static bool Sends(Echo? echo, bool echoing, bool echoStarted, bool sceneHost = true,
        string? lastEvent = null, bool plays = true) =>
        echo != null && plays && echo.Kind != Kind.HostOnly && !echoing && !echoStarted && lastEvent != "DISABLE" &&
        (echo.Kind is not (Kind.Lead or Kind.HostState) || sceneHost);

    /// <summary>Whether this game's entry of a HostOnly state runs without its sends.</summary>
    public static bool Silences(Echo echo, bool sceneHost) =>
        echo.Kind == Kind.HostOnly && !sceneHost && PlaysEchoes();

    /// <summary>The actions of a HostOnly state the other games' entries skip.</summary>
    public static bool HostOnlyActs(string actionType) => actionType is "SendEventByName";

    /// <summary>The actions of a Lead state the scene host's place plays in the other games (and their own entries skip).</summary>
    public static bool LeadPlays(string actionType) => actionType is "PlayAudioEventRandom" or "PlayAudioEvent"
        or "SpawnObjectFromGlobalPool" or "DoCameraShake";

    /// <summary>How many of a state's actions its game ran: all, or up to the one that left the state (an event this FSM
    /// sends itself switches after OnEnter, so ActivateActions stops at that action).</summary>
    public static int Ran(bool left, int activeIndex, int count) => left ? System.Math.Min(activeIndex + 1, count) : count;

    /// <summary>The indices of a Lead state's actions the other games play: its Lead actions the scene host's game ran.</summary>
    public static List<int> LeadPlayed(IReadOnlyList<string> actionTypes, int ran) {
        var played = new List<int>();
        for (var i = 0; i < actionTypes.Count && i < ran; i++) {
            if (LeadPlays(actionTypes[i])) played.Add(i);
        }

        return played;
    }

    /// <summary>The scene an echo is sent with (the receiver plays it in that room only): a Lead echo's object is pooled
    /// (GlobalPool's DontDestroyOnLoad scene), so the room's; the others' their object's own.</summary>
    public static string SentScene(Echo echo, string objectScene, string? room) =>
        echo.Kind == Kind.Lead && room != null ? room : objectScene;

    /// <summary>Whether this game plays another game's Lead echo: it is not the scene host.</summary>
    public static bool PlaysLead(Echo echo, bool sceneHost) => echo.Kind == Kind.Lead && !sceneHost && PlaysEchoes();

    /// <summary>Whether this game's own entry of a Lead state plays without its sounds.</summary>
    public static bool Mutes(Echo echo, bool sceneHost, string? lastEvent) =>
        echo.Kind == Kind.Lead && !sceneHost && lastEvent != "DEALT DAMAGE" && PlaysEchoes();

    /// <summary>Whether this game plays another game's echo: its own FSM still waits where the sender's was, or plays
    /// nothing itself (ownPlays: its Plays bool).</summary>
    public static bool Plays(Echo echo, string activeState, bool ownPlays = true) =>
        (echo.Waiting.Split('|').Contains(activeState) || !ownPlays) && PlaysEchoes();

    /// <summary>(0.7.1 sounds A, NOTES 3120) Whether another game's Sounds echo shows its Burst and flash at the sender's
    /// hero. Unlike its sounds, whatever this game's own FSM is doing: they go to a copy of the burst and to the other
    /// player's hero, so a spa this game's own hero bathes in shows both players' healing.</summary>
    public static bool ShowsBurst(Echo echo) => echo is { Kind: Kind.Sounds, Burst: not null } && PlaysEchoes() && ShowsLooks();

    /// <summary>Whether this state is one an echo of this FSM waits in: an FSM an echo started sends again from it.</summary>
    public static bool Waits(string objectName, string fsmName, string state) =>
        Echoes.Any(e => e.Fsm == fsmName && e.Object == Base(objectName) && e.Waiting.Split('|').Contains(state));

    /// <summary>Whether an echo is kept for a game whose FSM does not wait yet, and told again to one who comes into the
    /// room later: its player walks up to the Flower Queen after the other set her off. flower_opening's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Keeps(Echo echo) => echo.Late;

    /// <summary>Whether this state ends a Scene echo.</summary>
    public static bool Ends(Echo echo, string state) => echo.Last != null && echo.Last[^1] == state;

    /// <summary>Whether a Scene's state (its transitions) ran to its end before the state the doer came to next: what of it
    /// still waits here plays at once. One left by another event was cut short.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Finished(IEnumerable<(string Event, string To)> next, string to) =>
        next.Any(t => t.Event == "FINISHED" && t.To == to);

    /// <summary>Whether a Scene echo's state is told: its end only while this game's own scene runs (the Conductor is in
    /// Idle after each cough).</summary>
    public static bool SceneSends(Echo echo, string state, bool running) => running || !Ends(echo, state);

    /// <summary>The actions a Scene echo plays in the other game. detail: a CallMethodProper's component, a
    /// SendEventToRegister's or SendEventByName's event. An echo's own Acts too (its SendEventByName only its mix and
    /// shake events).</summary>
    public static bool SceneActs(string actionType, string? detail, Echo? echo) =>
        SceneActs(actionType, detail) || echo?.Acts?.Contains(actionType) == true && PlaysOwnActs() &&
        (actionType != "SendEventByName" || DruidEvents.Contains(detail));

    /// <summary>melody_follow+acts' twin skips it: a Scene plays only SceneActs' own, the Druid's clips and brew none.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlaysOwnActs() => true;

    public static bool SceneActs(string actionType, string? detail) => actionType switch {
        "AudioPlaySimple" or "AudioStop" or "AudioStopV2" or "SetAudioVolume" or "StartFadeOutAudioSource"
            or "DoCameraShakeV2" or "CancelCameraShake" or "PlayParticleEmitter" or "StopParticleEmitter"
            or "FadeNestedFadeGroup" or "GetAudioClipDuration" or "FloatSubtract" or "PlayAudioEvent" => true,
        "CallMethodProper" => detail == "CogCylinderPuzzle",
        "SendEventToRegister" => detail?.StartsWith("BG CHOIR") == true,
        _ => false
    };

    /// <summary>Whether an action of this game's own FSM is left off while another game's Scene of it plays here: a
    /// random wait that sends the echo's Hush (the Conductor's COUGH).</summary>
    public static bool Hushes(Echo echo, string actionType, string? finishEvent) =>
        echo.Hush != null && actionType == "WaitRandom" && finishEvent == echo.Hush && HushesOwn();

    /// <summary>probe_melody_scenes' twin skips it: this game's own Conductor coughs through another's scene, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HushesOwn() => true;

    /// <summary>The actions a State echo leaves off in the other game: what gives (a flea's SavedItemGetV2: a second flea
    /// and its popup), saves, holds or turns a hero, starts a talk or tells the room a fight began.</summary>
    public static bool LeavesOff(string actionType) => actionType is "SavedItemGetV2" or "SetPlayerDataBool"
        or "SetPlayerDataInt" or "SendEventToRegister" or "RunDialogue" or "EndDialogue" or "RunFSM" or "HeroTurnToFace"
        or "CheckQuestPdSceneBool" or "FaceObjectV2";

    /// <summary>The actions a Sounds echo plays in the other game.</summary>
    public static bool IsSound(string actionType) => actionType is "AudioPlayerOneShot" or "AudioPlayerOneShotSingle"
        or "PlayAudioEvent" or "AudioPlaySimple" or "PlayRandomAudioClipTable" or "AudioPlayRandomVoiceFromTable";

    /// <summary>The Fourth Chorus swipe rows' twin skips it (run_boss_sweep --skip): her swipes and their Swipe Dust as
    /// before, the copy's own SWIPE BOB lost to the host's Bob echo.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SwipesEchoed() => true;

    /// <summary>The Clover arena's dive flash row's twin skips it: each game's own arena flashes and shakes, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DiveFlashEchoed() => true;

    /// <summary>The Green Prince's gate close row's twin skips it: the other game's Clover gate stays open, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PrinceClosesEchoed() => true;

    /// <summary>probe_flower_opening's twin skips it: each game's opening waits for its own hero, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool OpeningEchoed() => true;

    /// <summary>probe_spa_heal's +looks twin skips it: another game's spa healing plays its sound here, not its burst
    /// or flash.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsLooks() => true;

    /// <summary>The state_echoes check's twin skips it: no echo plays here.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlaysEchoes() => true;
}
