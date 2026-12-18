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
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class StateEchoRule {
    public enum Kind {
        State,
        Sounds,
        Face,
        Lead,
        HostState,
        HostOnly
    }

    /// <summary>An FSM (by its object's name) whose states are echoed, the states sent, the states ("A|B") the other
    /// game's FSM must still be in to play one, and how it plays. Each echo carries the sender's facing.</summary>
    public sealed record Echo(string Object, string Fsm, string[] States, string Waiting, Kind Kind);

    /// <summary>The golem's swipes, HostOnly, and his platforms' Swipe Dust, a State echo (their twin's switch).</summary>
    private static readonly Echo Swipes = new("song_golem", "Control", ["Swipe L", "Swipe R"], "", Kind.HostOnly);
    private static readonly Echo SwipeDust = new("Song Golem Floor", "Control", ["Swipe Dust"], "Idle|Step", Kind.State);

    private static readonly string[] ConchHits =
        ["Floor Impact", "Wall Impact L", "Wall Impact R", "Roof Impact", "Break SFX", "Break"];

    public static readonly Echo[] Echoes = [
        new("Green Prince Boss NPC", "Dialogue", ["Tele Out"], "Wait for Enter", Kind.State),
        new("Flea Rescue Sleeping", "Call Out", ["Rescue 1"], "Sleeping", Kind.State),
        new("Flea Rescue Sleeping", "Call Out", ["Leave Antic"], "Rescue 2|Leave Antic", Kind.Face),
        // (0.7 sounds A, the easy ones) Hang_09's crafting table: the crafter's goes End to Gone, the other game's stayed
        // out in Idle until the room loaded again (probe_craft_pickup, NOTES 718); Gone only hides its two objects
        new("Craft Pickup", "FSM", ["Gone"], "Idle", Kind.State),
        new("Boss Scene", "Boss AI", ["Double V", "Double H", "H Then V", "V Then H"], "Dormant", Kind.Sounds),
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
        new("Conch Projectile Heavy", "Control", ConchHits, "", Kind.Lead)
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
                                   (e != Swipes && e != SwipeDust || SwipesEchoed()));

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
    /// object going away led to (PlayMaker's DISABLE: the sender left the room, by a door, a death or the menu).</summary>
    public static bool Sends(Echo? echo, bool echoing, bool echoStarted, bool sceneHost = true,
        string? lastEvent = null) =>
        echo != null && echo.Kind != Kind.HostOnly && !echoing && !echoStarted && lastEvent != "DISABLE" &&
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

    /// <summary>Whether this game plays another game's echo: its own FSM still waits where the sender's was.</summary>
    public static bool Plays(Echo echo, string activeState) => echo.Waiting.Split('|').Contains(activeState) && PlaysEchoes();

    /// <summary>Whether this state is one an echo of this FSM waits in: an FSM an echo started sends again from it.</summary>
    public static bool Waits(string objectName, string fsmName, string state) =>
        Echoes.Any(e => e.Fsm == fsmName && e.Object == Base(objectName) && e.Waiting.Split('|').Contains(state));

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

    /// <summary>The state_echoes check's twin skips it: no echo plays here.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlaysEchoes() => true;
}
