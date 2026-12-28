using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 sounds A) Sounds a boss's or enemy's FSM plays that SSMP did not send to the other games (NOTES 1420).
/// Unity-free, so SSMP.Tests compiles it.
/// - A register event that sets off the room's own FSMs: Bonetown's Skull King sends NPC COWER START from his Appear
///   and Invading Idle, which starts the room's invasion crowd (Skull King Audio Control) and makes its residents cower;
///   the friend's game never got it, so it heard no crowd.
/// - A turn's sound: FaceObjectV4, FaceObjectV5 and FaceObjectTk2dSpriteScale play their turn table when the body
///   turns (Lace's Idle: small_movement_cloak, the hornet_run_start clips). A copy turns by its scale and runs no
///   FaceObject, so 19 of 20 of Lace's turns were silent in the friend's game.
/// - A sing: EnemySingControl and PlayEnemySingAudio play a clip from a sing table on the body's own source, with a
///   random start time; never sent, so the friend heard no sing (Lace's Lace_long_laugh, the crawlers'
///   mossbone_crawler_sing).
/// </summary>
internal static class CopiedSounds {
    /// <summary>
    /// The register events a boss sends that set off its arena's stage objects (FSMs on objects that are no SSMP
    /// entities, so they run in each game and only got the event in the scene host's): the Savage Beastfly's thumps,
    /// Moss Mother's trap cocoons, Sister Splinter's spikes, the Widow's bells, the Bell Beast's falling bells, the Last
    /// Judge's gate pilgrims, a camera or music change, a defeated arena's end (Act 1's bosses, 2026-10-27). Events
    /// about the local hero (HERO DAMAGED, the parry prompts) or that summon enemies (SUMMON) stay the scene host's.
    /// </summary>
    private static readonly HashSet<string> StageRegisterEvents = [
        "THUMP", "CHAPEL MUSIC STOP", "BEAST DEFEATED", "COCOON DESTROY", "SPIKE SPREE", "SPIKE CLEANUP",
        "SPINNER MID DEATH", "KILL PILGRIMS", "FINAL PHASE", "BOSS DEATH", "TENSION STOP", "LEAVE",
        // (0.7 sounds A) Bonetown's Skull King's Appear and Invading Idle: the room's invasion crowd and cowering residents
        "NPC COWER START",
        // (0.7.2) the Roachkeeper Chef's stomps, swipes and dives: his arena's floor dips and splashes, its cauldrons bob
        "FLOOR SMASH",
        // (0.7.3) the Blue Angel's P3 Roar starts and ends her cave's rumble and falling rocks, and her Roar ends the intro's
        "START CRUMBLE", "END CRUMBLE"
    ];

    /// <summary>
    /// (0.7 sounds A) Register events on which the room's music regions switch themselves off: the Skull King's
    /// Invade Pause and Invading Idle send SKULL KING ENTER, and Bonetown's Music Region FSMs (Skull King Leave) turn
    /// their own object off on it. The friend's regions stayed on, so its hero crossing one mid-fight played the calm
    /// Bonetown cue over the fight music.
    /// </summary>
    private static readonly HashSet<string> MusicRegionEvents = ["SKULL KING ENTER"];

    /// <summary>
    /// (0.7.1 world) Register events on which a piece of an arena breaks, sent by an enemy's own FSM, which a copy doesn't run:
    /// Under_10's Understore Heavy lands and the Battle Floor under the fight falls; Ant_08's Bone Hunter Throw comes through a
    /// wall and smashes a platform; Hang_04's Song Heavy Sentry lands and the hanging lamp drops a step. The other games' floor,
    /// wall and platform stayed whole and their lamp up. Only those three rooms listen.
    /// </summary>
    private static readonly HashSet<string> RoomBreakEvents = ["FLOOR BREAKER", "ANT SMASH WALL", "ANT SMASH PLAT", "HEAVY SENTRY LAND"];

    /// <summary>Not inlined: arena_breaks' twin skips it, which gives false (the break stays the scene host's).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool PassesRoomBreaks() => true;

    /// <summary>Whether a SendEventToRegister's event goes on to the other games' listeners.</summary>
    internal static bool PassesRegisterEvent(string? name) => name != null &&
        (StageRegisterEvents.Contains(name) || MusicRegionEvents.Contains(name) && PassesMusicRegionEvents() ||
         RoomBreakEvents.Contains(name) && PassesRoomBreaks() ||
         name == DefeatFanfare && PassesDefeatFanfare());

    /// <summary>
    /// (0.7.1 sounds B) The defeat fanfare. Most bosses' corpses send it, and each game runs its own corpse; the Father of the
    /// Flame (Core Explode), the Unravelled (Death Blow) and the Fourth Chorus (Explode) send it from their own FSM, which
    /// a copy doesn't run, so only the scene host's game played it.
    /// </summary>
    private const string DefeatFanfare = "FANFARE BOSS DEFEAT";

    /// <summary>Not inlined: a twin skips it, which gives false (the fanfare stays the host's).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool PassesDefeatFanfare() => true;

    /// <summary>Not inlined: bonetown_music's twin skips it, which gives false (the music regions' events stay the host's).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool PassesMusicRegionEvents() => true;

    /// <summary>
    /// Whether a FaceObject's action is sent: only from a turn (its UpdateAnimation, in OnEnter or OnUpdate alike) whose
    /// turn tables picked (a pick of none, a table on its cooldown, is sent too: the copy then plays none). Its OnEnter
    /// alone sends nothing, so a turn in OnEnter is sent once; a turn with no table sends nothing.
    /// </summary>
    internal static bool SendsTurn(int picksInTurn, bool toldFromTurn) =>
        picksInTurn > 0 && toldFromTurn && CopiesTurnsAndSings();

    /// <summary>
    /// The start time a copied sing plays its clip from: the scene host's, kept inside the clip (a time at or past
    /// its end would not play), or 0 when the host's is not known.
    /// </summary>
    internal static float SingStart(float? hostTime, float clipLength) =>
        hostTime is { } time && time >= 0f && time < clipLength ? time : 0f;

    /// <summary>
    /// (0.7 sounds A, NOTES 1629) Whether a PlayAudioEventRandomBool is sent: when the scene host's played it (its
    /// doPlay true). A Bone Worm's Antic, Drop Start and Dig 1 play its fall and ground thud with one, doPlay its Play
    /// Sounds, which its nest sets (Bone Worm Nest's Spawn, z Do Sounds); SSMP never sent the type, so the friend heard
    /// none of them (NOTES 281, 282). The copy plays it whatever its own doPlay holds.
    /// </summary>
    internal static bool SendsRandomBool(bool doPlay) => doPlay && CopiesRandomBools();

    /// <summary>Not inlined: a check's twin skips it, which gives false (no PlayAudioEventRandomBool is sent).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CopiesRandomBools() => true;

    /// <summary>Not inlined: a check's twin skips it, which gives false (no turn or sing goes to the other games).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CopiesTurnsAndSings() => true;
}
