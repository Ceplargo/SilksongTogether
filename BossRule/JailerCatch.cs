using System;
using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.7.1 hits) A Slab Jailer's stomp catches any player it takes (Bone_East_04c, Greymoor_05, Shadow_21). His Control's
/// catch acts on "Hero", in each game that game's own hero, and only the game running the room runs it: another player was
/// hit and pushed, never caught (NOTES 2820). The rules of JailerCatches: which steps the room's game shows of a catch that
/// is another game's, how long the hero's own clips hold it, and how the caught player's catch goes on if his copy goes.
/// Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class JailerCatch {
    public const string Prefix = "JailerCatch:";
    public const string First = "Catch Start", Last = "Start Caged Sequence", LetsGo = "Stomp Land";

    private const string On = "1|", Off = "0|", No = "x|";

    /// <summary>The rooms with this catch (every room dump with a Start Caged Sequence state).</summary>
    private static readonly HashSet<string> Rooms = ["Bone_East_04c", "Greymoor_05", "Shadow_21"];

    /// <summary>The catch's states in order; Is Cursed?'s other way out (a cursed hero kills him) is not among them.</summary>
    public static readonly string[] States = [
        First, "Catch Land", "Catch Recover", "Catch Recover 2", "Caught", "Rune Flash 1", "Rune Flash 2", "Rune Flashing",
        "Rune Explode", "Capture Flash", "Wipe", "Audio Cut", "Is Cursed?", "Pause", "Record if Challenge Heard", Last
    ];

    /// <summary>The Jailer's parts a shown catch leaves on, by his FSM's variables: off again as he lets go.</summary>
    public static readonly string[] Parts = [
        "Stomp Collider", "Catch Collider", "Capture Cage", "Cage Rune", "Capture Glow 1", "Capture Glow 2", "Capture Flash",
        "Strike Burst"
    ];

    /// <summary>The steps that only show the Jailer: his clips, sounds, parts, body and the waits between them.</summary>
    private static readonly HashSet<string> ShowSteps = [
        "Tk2dPlayAnimation", "Tk2dPlayAnimationWithEvents", "PlayAudioEvent", "PlayRandomAudioClipTable",
        "ActivateGameObject", "ActivateGameObjectDelay", "SetInvincible", "SetVelocity2d", "GetVelocity2d", "FloatCompare",
        "SetIsKinematic2d", "Wait"
    ];

    public static bool HasCatch(string? scene) => scene != null && Rooms.Contains(scene);

    public static bool Holds(string? state) => state != null && Array.IndexOf(States, state) >= 0;

    /// <summary>
    /// Whether the room's game runs a step of a catch that is another game's: never one on its own hero, its save, its
    /// screen or the Jailer's health, and a shake only where the Jailer is in view. The Black Wipe is the caught player's
    /// screen. A state with every step off passes at once; the show then stands in Is Cursed?, which only its test leaves,
    /// until he lets go.
    /// </summary>
    public static bool Shows(string step, bool onHero, string? part, bool shakesInView) =>
        !onHero && part != "Black Wipe" && (ShowSteps.Contains(step) || (step == "DoCameraShake" && shakesInView));

    /// <summary>The hero's clip a state of the catch waits for, or null: the show, which leaves the hero alone, waits as
    /// long.</summary>
    public static string? HeroClip(string? state) => state switch {
        "Catch Recover" => "Collect Normal 1 Q",
        "Catch Recover 2" => "Collect Normal 3",
        _ => null
    };

    /// <summary>What a caught player's own catch does next.</summary>
    public enum Next { Goes, TakesOriginal, Waits, Frees, Ends }

    /// <summary>How long a catch whose copy went waits for the room's own Jailer to run here.</summary>
    private const float WaitS = 2f;

    /// <summary>
    /// The caught player's catch, each frame. Applied (HeroSlabCapture.ApplyCaptured) it always ends in the Slab, whatever
    /// goes. A copy gone before that is the room's game leaving (the original, which this game now runs, goes on from the
    /// same state) or a Jailer that went with it (the hero is let go, as when the room's game refused the catch).
    /// </summary>
    public static Next Step(string state, bool applied, bool refused, bool runs, bool originalRuns, float goneFor) =>
        applied ? Next.Ends
        : refused || !Holds(state) ? Next.Frees
        : runs ? Next.Goes
        : originalRuns ? Next.TakesOriginal
        : goneFor < WaitS ? Next.Waits
        : Next.Frees;

    /// <summary>Whether the way to the Slab is begun here: the capture is applied, and the scene change his last state
    /// begins in the same step has not come.</summary>
    public static bool SendsOn(bool transitioning, float appliedFor) => !transitioning && appliedFor >= WaitS;

    /// <summary>The state from which the catch's delivery break runs in the caught player's game. The game breaks them at the
    /// landing; a catch the room's game refuses by then changed nothing.</summary>
    public static bool BreaksDeliveries(string state) => Array.IndexOf(States, state) >= Array.IndexOf(States, "Caught");

    /// <summary>What a game does with the word that another's hero is caught.</summary>
    public enum Answer { Nothing, Shows, Stands, Refuses }

    /// <summary>
    /// Only the game running the room answers; a bystander's sees the catch from that game, and starts none. A catch stands
    /// while the Jailer lives there, wherever he is by then (the copy catches a delay late): shown, unless he already holds
    /// someone. Dead or gone, it is refused, and the caught player's game lets its hero go.
    /// </summary>
    public static Answer Hears(bool runsRoom, bool alive, bool holding) =>
        !runsRoom ? Answer.Nothing : !alive ? Answer.Refuses : holding ? Answer.Stands : Answer.Shows;

    /// <summary>Whether a hero his stomp reached can be held: not one dead, dying on a hazard, respawning or between rooms.</summary>
    public static bool Takes(bool dead, bool hazardDeath, bool respawning, bool transitioning) =>
        !dead && !hazardDeath && !respawning && !transitioning;

    /// <summary>How long a shown catch lasts with no word of its player; it frees the Jailer only, never the player.</summary>
    private const float ShownS = 25f;

    /// <summary>Whether the Jailer lets go of a shown catch: every caught player gone, or no word for too long.</summary>
    public static bool LetsGoNow(int held, float shownFor) => held == 0 || shownFor >= ShownS;

    public enum Word { Caught, Free, Refused }

    public static string Text(string player, Word word) => word switch {
        Word.Caught => On, Word.Free => Off, _ => No
    } + player;

    /// <summary>The player a word names and what of it, or null.</summary>
    public static (string Player, Word Word)? Parse(string text) =>
        text.Length <= On.Length ? null
        : text.StartsWith(On, StringComparison.Ordinal) ? (text.Substring(On.Length), Word.Caught)
        : text.StartsWith(Off, StringComparison.Ordinal) ? (text.Substring(Off.Length), Word.Free)
        : text.StartsWith(No, StringComparison.Ordinal) ? (text.Substring(No.Length), Word.Refused)
        : null;
}
