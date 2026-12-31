using System;
using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.5 World B, UNDERSTORE) Hazards whose steps each game takes by itself: the grind platforms (Under_03b, Under_06,
/// Under_14) drop on their own clock or on their room controller's DROP (Under_06's controller picks its pattern by
/// where its own hero stands) and pick one of three sprites, each with its own damage box, at random with a random flip;
/// Under_06's junk chutes flow on that controller's START and STOP; (5b) Arborium_07's lightning strikes on its own
/// hero's range and a random pause; (0.5.1) the Coral King's roar spikes (Memory_Coral_Tower): Roar Spikes' Do Spikes
/// picks one of its Spike Holders at random and sends it SPIKE UP. A game that is not its room's scene host leaves
/// those events to the scene host's words (<see cref="StepFollow"/>), which name the step, the pick and the flip.
/// </summary>
internal static class StepFollows {
    /// <summary>A room word's prefix: "Step:" then a word (path "|" state "|" pick "|" flip).</summary>
    public const string Prefix = "Step:";

    // a following game's platform still waiting this long after this game took its room over had its DROP SELF left
    // to the scene host's words (its WaitBool fires once): it waits 1 s, so 3 s is a step that never came
    private const float RestartS = 3f;

    // the Uppercut Spear rises after it comes into Attack (its warning before that): a told x moves it until this
    private const float PlaceByS = 0.5f;

    private const string Chute = "junk_chute_ manual";

    // (object name prefix, its FSM, the events a following game leaves to the scene host, the states those are left in
    // (none: any), the states told, the state a told one is taken from, whether it picks a sprite, the states the scene
    // host's game starts again when left waiting, the state where a following game's left event asks the scene host to
    // wake its own, the event that wakes it, and whether a told state is told on the event that enters it, not from a
    // look: a state entered and left in one frame)
    private static readonly (string Name, string Fsm, string[] Events, string[] From, string[] Told, string[] Enter,
        bool Picks, string[] Restart, string WakeIn, string WakeEvent, bool OnEvent)[] Kinds = [
        // Choose Sprite picks and flips in one frame and goes on to Antic Grind (1 s): told from Antic Grind, taken
        // from Choose Sprite (its SetPosition puts the platform back at its top first)
        ("Understore Grind Plat", "Control", ["DROP", "DROP SELF"], [], ["Antic Grind"], ["Choose Sprite"], true,
         ["Drop Pause"], "", "", false),
        (Chute, "Control", ["START", "STOP"], [], ["Flow", "Pause"], ["Flow", "Pause"], false, [], "", "",
         false),
        // (0.5 World B, 5b) Arborium_07's lightning (A, B): Idle waits for its own hero in its Attack Range (ENTER) or
        // its parent's ATTACK, then Antic (a Wait), Explode (the damager, a multi-hit wounder) and Zap Pause (a
        // WaitRandom of 0.75 to 1.25 s) back to Antic while that hero stays in range; each game's strikes ran on its own
        // clock, about 0.27 s apart. A following game leaves the starts to the scene host's told Antic, and its own hero
        // in range wakes the scene host's (whose own hero may be out of range). The parent (Zap Worm Lightning Control,
        // also "Control") has none of these states and runs as it is
        ("Zap Worm Lightning", "Control", ["ENTER", "ATTACK", "FINISHED"], ["Idle", "Start Pause", "Zap Pause", "Shift"],
         ["Antic"], ["Antic"], false, ["Zap Pause"], "Idle", "ATTACK", false),
        // (0.5.1 Enemies B, Task 8) the Coral King's roar spikes: a Spike Holder's Control goes State 1, SPIKE UP, State 2
        // (SPIKE UP to its Coral Spikes, two AverageShakes) and back to State 1 in that frame. Each game's Roar Spikes
        // picked its own holder (the final build's boss sweep: Holder 1 on one screen, Holder 3 on the other). A following
        // game leaves its own pick's SPIKE UP to the scene host's, told as the scene host's holder takes it
        ("Spike Holder", "Control", ["SPIKE UP"], ["State 1"], ["State 2"], ["State 2"], false, [], "", "", true),
        // (0.6 World B, 6a B) the Bell Eater's death (Bellway_Centipede_Arena): Centipede Control's Can Die waits for
        // CENTIPEDE DYING from the head's and butt's own Death Control, which a following game's copies never run; its
        // fight stayed at Can Die, the arena's BodyWall Hero Blockers shut and no Bell Beast NPC (NOTES 1303). A
        // following game takes the scene host's Death Head Antic (a 1.5 s Wait) and runs the rest itself: the walls'
        // WALL EXPLODE, Spit Head Out, Bell Best Appear
        ("Centipede Control", "Control", [], [], ["Death Head Antic"], ["Death Head Antic"], false, [], "", "", false),
        // (0.7.1 looks) the Coral King's Uppercut Spear: SPEAR takes it from Idle through Dir and Set L or Set R (8.21 units
        // beside Hero_Hornet(Clone), each game's own hero) to Attack (the spear's warning on, then it rises; a 2 s Wait) in
        // one frame. A following game runs all that itself and takes only the told x (Places)
        ("Uppercut Spear", "Control", [], [], ["Attack"], ["Attack"], false, [], "", "", false),
    ];

    /// <summary>A following game's word to the scene host, in a word's state: wake this FSM (its own hero is in range).
    /// </summary>
    public const string Wake = "(wake)";

    /// <summary>Which kind of followed step an FSM is, or -1.</summary>
    public static int KindOf(string objectName, string fsmName) {
        for (var i = 0; i < Kinds.Length; i++) {
            if (objectName.StartsWith(Kinds[i].Name, StringComparison.Ordinal) && Kinds[i].Fsm == fsmName) return i;
        }

        return -1;
    }

    /// <summary>Whether a following game leaves this event, in this state (null: any), to the scene host's words.</summary>
    public static bool Blocks(int kind, string eventName, string? state = null) =>
        kind >= 0 && Array.IndexOf(Kinds[kind].Events, eventName) >= 0 &&
        (Kinds[kind].From.Length == 0 || state == null || Array.IndexOf(Kinds[kind].From, state) >= 0);

    /// <summary>(0.7.4) Whether an event a following game left to the scene host's words is given to its FSM once this game
    /// takes the room over with the FSM still waiting there: a junk chute's own clock fires once, and one that fired while
    /// the leaver's next room loaded had no word to come, so the chute stood for good, its spikes across the way (NOTES
    /// 4407). Not the START of Grind Plat Control's two (L, R): their controller's next pattern sends another.</summary>
    public static bool GivesLeft(string objectName, string eventName) =>
        objectName.StartsWith(Chute, StringComparison.Ordinal) &&
        !(eventName == "START" && (objectName.EndsWith(" L", StringComparison.Ordinal) || objectName.EndsWith(" R", StringComparison.Ordinal)));

    /// <summary>Whether a following game's left event, in this state, asks the scene host to wake its own FSM.</summary>
    public static bool Wakes(int kind, string state, string eventName) =>
        kind >= 0 && Kinds[kind].WakeIn.Length > 0 && state == Kinds[kind].WakeIn && Blocks(kind, eventName, state);

    /// <summary>The event the scene host's game sends its FSM when asked to wake it, or "" (it is not woken): only
    /// from the state that waits for it.</summary>
    public static string WakeEventOf(int kind, string state) =>
        kind >= 0 && Kinds[kind].WakeIn.Length > 0 && state == Kinds[kind].WakeIn ? Kinds[kind].WakeEvent : "";

    /// <summary>Whether the scene host's game tells the room when its FSM comes into this state.</summary>
    public static bool Tells(int kind, string state) => kind >= 0 && Array.IndexOf(Kinds[kind].Told, state) >= 0;

    /// <summary>The state a following game sets for a told one.</summary>
    public static string EnterOf(int kind, string told) {
        var i = kind >= 0 ? Array.IndexOf(Kinds[kind].Told, told) : -1;
        return i >= 0 ? Kinds[kind].Enter[i] : told;
    }

    /// <summary>Whether the scene host's game tells the room as its FSM takes the event that enters this state (a state
    /// entered and left in one frame, which a look each frame never sees).</summary>
    public static bool TellsOnEvent(int kind, string state) => OnEvent(kind) && Tells(kind, state);

    /// <summary>Whether the kind's told states are told on the event that enters them, not from a look.</summary>
    public static bool OnEvent(int kind) => kind >= 0 && Kinds[kind].OnEvent;

    /// <summary>Whether the kind picks a sprite and flip that a following game takes.</summary>
    public static bool Picks(int kind) => kind >= 0 && Kinds[kind].Picks;

    /// <summary>Whether a following game's object takes the scene host's x with the step: the Uppercut Spear stands beside
    /// "the hero", each game's own.</summary>
    public static bool Places(int kind) => kind >= 0 && Kinds[kind].Name == "Uppercut Spear";

    /// <summary>A told x, in a word's pick.</summary>
    public static string PlaceWord(float x) => x.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>The x a following game's object takes from a word's pick, or null (the kind takes none, or no number).
    /// </summary>
    public static float? PlaceOf(int kind, string pick) =>
        Places(kind) && float.TryParse(pick, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
        !float.IsNaN(x) && !float.IsInfinity(x) ? x : null;

    /// <summary>When a following game's object takes a told x.</summary>
    public enum Placing { Never, Now, AsItComes }

    /// <summary>When a told x is taken: at once in the told state before it rises, not once it rises, and kept for its
    /// coming in any other state (the word came first).</summary>
    public static Placing PlacingOf(int kind, string state, float secondsIn) =>
        !Tells(kind, state) ? Placing.AsItComes : secondsIn < PlaceByS ? Placing.Now : Placing.Never;

    /// <summary>Whether a kept x is still for the spear that comes now.</summary>
    public static bool StillKept(float age) => age <= 1f;

    public static string Word(string path, string state, string pick, int flip) =>
        string.Join("|", path, state, pick, flip.ToString(CultureInfo.InvariantCulture));

    public static bool TryParse(string word, out string path, out string state, out string pick, out int flip) {
        path = state = pick = "";
        flip = 0;
        var parts = word.Split('|');
        if (parts.Length < 4) return false;
        // a path can hold no "|", but read from the end all the same
        var n = parts.Length;
        if (!int.TryParse(parts[n - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out flip)) return false;
        pick = parts[n - 2];
        state = parts[n - 3];
        path = string.Join("|", parts, 0, n - 3);
        return path.Length > 0 && state.Length > 0;
    }

    /// <summary>Whether an FSM this game runs now (its room's scene host) starts its state again: a platform left in Drop
    /// Pause, a lightning left in Zap Pause, past RestartS (a following game left the event that ends it to the scene
    /// host's words, and it fires once).</summary>
    public static bool Restarts(int kind, bool sceneHost, string state, float secondsIn) =>
        kind >= 0 && sceneHost && Array.IndexOf(Kinds[kind].Restart, state) >= 0 && secondsIn >= RestartS;
}
