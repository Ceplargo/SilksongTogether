using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.4, NOTES 4080) Which of the things an enemy's own script flings from the pool the scene host's game follows,
/// without a list: every one with a body that can hurt a hero, or that holds one. Each game replayed the fling and then
/// flew its own, so one a player knocked away flew on at the other. Also what a needle's knock on a followed one does:
/// the striker's game sends where it went and how fast, and the scene host's game decides. Unity-free, so SSMP.Tests
/// tests it.
/// </summary>
internal static class ThrownRule {
    /// <summary>The event the game sends a thing a needle knocks (DamageHero.NailClash).</summary>
    public const string Knocked = "PARRIED";

    /// <summary>What a ThrownBreak names in place of an FSM: a knock (GlobCatches.Took is the other).</summary>
    public const byte Knock = 254;

    /// <summary>What a ThrownBreak names in place of an FSM: a burst's spike broke on that game's player.</summary>
    public const byte SpikeBroke = 253;

    /// <summary>Whether a Crystal Drifter's spike has broken. Each game puts a burst's spikes at the same places and nobody
    /// follows them; a needle's break is shared by the copied swing, one that hurt a player was not, and stood 0.3 s more in
    /// the other games. One that hurts as it grows doesn't break.</summary>
    public static bool Broke(bool active, string? state) => !active || state is "Break" or "Recycle";

    /// <summary>How long past a round trip the striker's copy flies by itself with no word of its knock, s.</summary>
    private const float WaitS = 0.25f;

    /// <summary>How long that copy takes to fall back in step, s: 3 units ahead at 100 ms, it still goes on at 28 a second.</summary>
    private const float FadeS = 0.3f;

    /// <summary>What OffLeft eases, units, and how fast, s.</summary>
    private const float EasesU = 3f, EaseS = 0.05f;

    /// <summary>Whether a flung thing is followed. A blast or a slash has no body: its thrower makes it on each screen.
    /// </summary>
    public static bool Follows(string name, bool ofEnemy, bool body, bool hurts) =>
        ofEnemy && body && (hurts || GlobCatches.Catches(name)) && On();

    /// <summary>The scene host: whether what is flung now is followed at all. Not once this game leaves the room
    /// (LeaveWindow): its words stop soon after, and one flung then stood in the air in the other game for 0.1 to 0.2 s, until
    /// the room changed hands. It flies there by its own body, as those do that were in the air when the unload began (this
    /// game's pool took them back, so the other game let them go).</summary>
    public static bool Numbers(bool leaving) => !leaving;

    /// <summary>Whether a thing the enemy's script spawns, and only then gives its speed, counts as flung: the Coral
    /// Hunter's sickle thrown from the ground. Its air and wall throws are flings; this one was eased nowhere and stepped
    /// back up to 2.0 units on the other screen (NOTES 4105).</summary>
    public static bool FlungAfter(string name) =>
        name.StartsWith("Coral Hunter Sickle", System.StringComparison.Ordinal) && On();

    /// <summary>The scene host: whether another player's knock is taken: the thing is still in the flight the striker saw,
    /// neither broken nor knocked by anybody since.</summary>
    public static bool TakesKnock(byte state, byte seenState, byte knocks, byte seenKnocks) =>
        state == seenState && knocks == seenKnocks;

    /// <summary>The striker's game: whether its copy still flies by itself, the host's word in hand being from before the
    /// knock. One that never comes (it was not taken) ends the wait, and the copy follows again.</summary>
    public static bool AwaitsWord(byte hostKnocks, byte seenKnocks, bool sameState, float since, float roundTrip) =>
        GivesAgain(hostKnocks, seenKnocks) && sameState && since < roundTrip + WaitS;

    /// <summary>The striker's game, as that wait ends: whether its copy is given the scene host's state afresh, the knock not
    /// taken. One taken left the copy where the host's is: a javelin that had stuck meanwhile flew again, 2 units into the
    /// floor.</summary>
    public static bool GivesAgain(byte hostKnocks, byte seenKnocks) => (byte) (seenKnocks - hostKnocks) < 128;

    /// <summary>The striker's game: how much of its copy's lead on the scene host's is left <paramref name="since"/> s after
    /// the word came: it flew ahead by itself meanwhile, and is let fall back in step, not put back at once. None once the host's has landed: it went on into the ground.</summary>
    public static float LeadLeft(float since, float hostSpeed) =>
        hostSpeed < 1f ? 0f : System.Math.Max(0f, 1f - since / FadeS);

    /// <summary>The other games: how much of a flung copy's place off the scene host's (<paramref name="off"/> units) is left
    /// after a frame of <paramref name="frame"/> s. It flew on by itself, and a word a moment late or early, or its wall met
    /// before the host's word of it, put it back up to 1.4 units in one frame. Further off it is put right at once,
    /// and so is one that doesn't fly by itself between two placements: it would trail behind for its whole flight.</summary>
    public static float OffLeft(float off, float frame, bool flies = true) => !flies || off > EasesU ? 0f : (float) System.Math.Exp(-frame / EaseS);

    /// <summary>Whether a flung thing lies or sticks still: <paramref name="moved"/> units since its last send, which said
    /// <paramref name="speed"/>.</summary>
    public static bool Still(float moved, float speed) => moved < 0.05f && speed < 0.1f;

    /// <summary>The scene host: how long after an enemy's last regular update the next one goes, s. Landed darts and pins lie
    /// there for 71 to 99% of their time (NOTES 4083): with nothing else out they go twice a second, well within the time
    /// a copy waits for word (ThrownPrediction.MaxWait), once three updates in a row (<paramref name="stillSends"/>) said
    /// so (a lost one is said again) and no player came in just now. One in flight goes ten times a second: its way is
    /// reckoned (ThrownPrediction), and 0.1 s and a lag of 100 ms are still within the time a copy flies on by it. A turn
    /// or a new state goes at once as ever. The usual pace for an enemy with anything else out
    /// (<paramref name="byRule"/>).</summary>
    public static float SendEvery(bool byRule, int stillSends, float sinceEntry, float usual) =>
        !byRule || sinceEntry <= 3f || !On() ? usual : stillSends >= 3 ? 0.5f : 0.1f;

    /// <summary>How far off its predicted way a flung thing at this <paramref name="speed"/> may be before an update goes out
    /// at once: a body moves in physics steps, so between two it is up to a step's way off. A stake at 30 units a second
    /// went out at nearly every frame for that alone (NOTES 4083).</summary>
    public static float MayBeOff(float usual, float speed, float step) => usual + speed * step;

    /// <summary>How long past the body's last physics step an update is written, the half step it is late on average left
    /// out: a body stands between two steps, so an update told its place up to a step old. A struck pin's copy went back
    /// 1.0 units on one.</summary>
    public static float PastStep(bool byRule, float now, float lastStep, float step) =>
        byRule && On() ? System.Math.Max(0f, System.Math.Min(now - lastStep, step)) - step / 2f : 0f;

    /// <summary>The scene host: whether a flung thing goes out as standing still though its body keeps its speed: this
    /// game's time stands. A needle's clash freezes the striker's whole game for 0.28 s (the Crowman's sword alone lets
    /// it), and the other games' copy flew on 6 units and jumped back.</summary>
    public static bool Stands(bool byRule, float timeScale) => byRule && timeScale == 0f && On();

    /// <summary>The scene host: whether that goes out now: as it begins and ends, and every tenth of a second between (its
    /// own clock stands): with the one word lost, a sword's copy flew on 4.5 units.</summary>
    public static bool SaysStands(bool stands, bool said, float since) => stands != said || stands && since >= 0.1f;

    /// <summary>The other games: whether a flung copy that never flew yet gets the body it flies with, its own still held
    /// (<paramref name="held"/>) and the scene host's not (it sends its fall, <paramref name="gravity"/>). An update that
    /// came before the copy's script had let its body go kept it held, and a pin went half a unit past each update and
    /// stood till the next.</summary>
    public static bool LetsFly(bool held, bool flew, float gravity) => held && !flew && float.IsFinite(gravity) && On();

    /// <summary>The scene host: whether a flung thing whose last update had its body free (<paramref name="told"/>) holds
    /// it now: it burst or stuck, which goes out at once. A held body has no way to be off, so a glob that burst on a player
    /// was told a tenth of a second later, and its copy flew on 2 to 3 units.</summary>
    public static bool Lands(bool byRule, bool told, bool free) => byRule && told && !free && On();

    /// <summary>The other games: whether a flung copy's way meets the ground: the line from the scene host's last place hits
    /// some <paramref name="fraction"/> of the way on. One that starts in it was let through there by the scene host's
    /// game: a pin flung along the floor stood at each update's place till the next, a tenth of a second.</summary>
    public static bool Meets(bool hit, float fraction) => hit && fraction > 0f;

    /// <summary>The other games: whether a copy that lands here rests until a newer update: the one in hand is from the
    /// flight. A flung one's that says it stopped there too is the landing: a sickle lay 1 unit off for 0.2 s more.</summary>
    public static bool WaitsForWord(bool flung, float hostSpeed) => !flung || hostSpeed >= ThrownPrediction.Stopped || !On();

    /// <summary>What a hurt box deals and whether it is on, in one byte: a knock turns some off and sets others to 0.
    /// </summary>
    public static byte PackHurt(int amount, bool on) => (byte) (System.Math.Max(0, System.Math.Min(amount, 127)) | (on ? 0 : 128));

    /// <summary>PackHurt's two, read again.</summary>
    public static (int Amount, bool On) Hurt(byte packed) => (packed & 127, packed < 128);

    /// <summary>The switch a twin skips: every fling is each game's own again, and no knock is told.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool On() => true;
}
