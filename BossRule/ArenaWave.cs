using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>What a following game does with one of its wave arenas for the scene host's (ArenaWaves).</summary>
internal enum WaveStep { None, Start, Wave }

/// <summary>
/// (coop) The step an ordinary wave arena takes in a game that does not run its room, for the wave the scene host's
/// arena reached. Unity-free, so it is tested without the game.
/// </summary>
internal static class ArenaWave {
    /// <summary>
    /// Start (the arena's own start: its gates shut) once the scene host's started and this one has not; then Wave (the
    /// next wave) while the waves this game started are behind the host's. Nothing once it ended here, or with no host
    /// wave yet (-1). kicked: the last wave this game started, or its own current wave, whichever is later.
    /// </summary>
    public static WaveStep For(bool started, bool completed, int kicked, int hostWave) =>
        completed || hostWave < 0 ? WaveStep.None
        : !started ? kicked < 0 ? WaveStep.Start : WaveStep.None
        : kicked < hostWave ? WaveStep.Wave : WaveStep.None;

    /// <summary>
    /// (0.7 looks, the Slab Key) The waves a following arena starts as the scene host's win ends it here: each the
    /// host's reached and this game has not started yet. A last wave that ends at once comes in the same frame as its
    /// win: Slab_16's reward wave (Battle Cloaked Scene's Wave 5 - Item, 9 ms before the win), whose start flings
    /// Slab Key B, never ran in the following game, so the key showed in one game only. None while this arena's own
    /// battle never started (it only opens).
    /// </summary>
    public static int[] AtEnd(bool started, int kicked, int hostWave) =>
        started && hostWave > kicked ? Enumerable.Range(kicked + 1, hostWave - kicked).ToArray() : [];

    /// <summary>
    /// (0.5 enemies A, 5c A) Whether ArenaWaves follows a room's arenas: every ordinary room's, and a room the boss
    /// catalog lists too while followsCatalog (the twin's switch). The Swamp Shaman's Shadow_18 is a catalog room: the
    /// friend's arena counted its own enemies and stopped at its third wave of six, so its Wave 5 trap swings and the
    /// boss's own wave never started there (probe_swing_trap).
    /// </summary>
    public static bool Followed(bool catalog, bool followsCatalog) => !catalog || followsCatalog;

    /// <summary>
    /// In a catalog room a following game takes only Wave steps: its arena's start stays BossRule's StartGate's (the
    /// fight's hold until everyone is in) and its end EndFollowed's (the scene host's win). late: the start too, for a
    /// player back in a fight that is on (StartsLate).
    /// </summary>
    public static WaveStep InRoom(bool catalog, WaveStep step, bool late) =>
        catalog && !late && step == WaveStep.Start ? WaveStep.None : step;

    /// <summary>How long the scene host's arena has run before a catalog room's starts here by the follow (seconds): in a
    /// fight that starts in both games, this game's starts by its own way in the same moment, and a second
    /// BattleScene.StartBattle within the first's start pause starts the first wave twice.</summary>
    public const float LateS = 2f;

    /// <summary>
    /// (0.7.1 looks, NOTES 2856) Whether a catalog room's arena starts here by the follow: a player who left a fight and
    /// came back into it was told of no start, so its gates stayed open and it could walk out of a fight the other was
    /// shut into (the Summoned Saviour, Bone_East_25's guard). inFight: StartGate.InFight. Not once the fight was won:
    /// nothing would end it.
    /// </summary>
    public static bool StartsLate(bool inFight, bool won, float hostOnS) => inFight && !won && hostOnS >= LateS;

    /// <summary>
    /// (0.7.1 looks) Whether a player in a boss's fight is inside its arena: past that, the arena's own box is asked only
    /// where the fight's area is the whole room (Bone_East_25: at the door, its gates would shut the player out). An arena
    /// its boss starts can have a box the game never uses (the Summoned Saviour's lies outside his room).
    /// </summary>
    public static bool InsideArena(bool roomWide, bool hasBox, bool heroInBox) => !roomWide || !hasBox || heroInBox;

    /// <summary>A wave message's text: the arena's path and the wave.</summary>
    public static string Message(string path, int wave) => $"{path}|{wave}";

    /// <summary>A wave message's arena path and wave, or null if it is not one.</summary>
    public static (string Path, int Wave)? Parse(string text) {
        var bar = text.LastIndexOf('|');
        return bar > 0 && int.TryParse(text.Substring(bar + 1), out var wave) ? (text.Substring(0, bar), wave) : null;
    }

    /// <summary>
    /// (Ant_05b's lead rejoin) Whether a wave's child is an enemy the room's runner killed: SSMP sets the original's hp
    /// to its copy's, 0 at the copy's death, but the original stays a child of its wave, which the arena counts. hp: its
    /// HealthManager's, null with none.
    /// </summary>
    public static bool Gone(int? hp) => hp <= 0;

    /// <summary>
    /// (0.7.3) Whether a wave's child is scenery that holds a living enemy: Bay_Fort_04's hammocks, health 0 from the
    /// start (began), are the wave's children and each has a pirate asleep in it. The takeover took all four for the
    /// runner's kills, their pirates with them. inside: the health of the enemies in it.
    /// </summary>
    public static bool Holds(int? began, IEnumerable<int> inside) => began <= 0 && inside.Any(hp => hp > 0);

    /// <summary>Whether this game has just taken over the room's arenas: it followed them, and it runs the room now.</summary>
    public static bool TakesOver(bool followed, bool sceneHostNow) => followed && sceneHostNow;

    /// <summary>
    /// (0.7.2) Whether an arena this game takes over counts its enemies again at once. waveStarted: when its latest wave
    /// started here, null while that wave is in its start delay; lastFrame: the time of the frame before this one. The
    /// game's own StartWave counts OwnCountS after the wave's start: before that a count here would come twice, and end
    /// the wave twice, which starts the next one twice.
    /// </summary>
    public static bool CountsNow(float? waveStarted, float lastFrame) => lastFrame - waveStarted >= OwnCountS;

    /// <summary>How long after a wave's start BattleScene.StartWave counts its enemies (seconds).</summary>
    private const float OwnCountS = 1f;

    /// <summary>The event a wave sends its children's FSMs as it starts (BattleWave.WaveStarted).</summary>
    public const string BattleStart = "BATTLE START";

    /// <summary>
    /// (Dock_08's lead rejoin, 0.4) Whether a wave child's FSM gets its wave's BATTLE START again as this game takes the room
    /// over: the wave started in this game while it followed (its start sent to SSMP's switched-off original, which lost
    /// it), and the FSM's state still waits for it (one of its transitions is on it). events: its state's transitions'.
    /// </summary>
    public static bool WakesAgain(bool startedWhileFollowing, IEnumerable<string> events) =>
        startedWhileFollowing && events.Contains(BattleStart);

    /// <summary>
    /// (0.7.1 sounds A, S25) Whether a room's own FSM above a following arena gets the BATTLE START its boss sent up in the
    /// scene host's game: that game's arena started (hostWave 0 or more) and this FSM's state waits for it. The Summoned
    /// Saviour's room waits so in Summon Burst, past this player's own talk, its encounter camera held until then.
    /// </summary>
    public static bool StartsRoom(int hostWave, IEnumerable<string> events) =>
        hostWave >= 0 && events.Contains(BattleStart);
}
