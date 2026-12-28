using System;
using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.4 world Task 16) Damaging world hazards each game moves on its own clock from the moment it loads the room, so
/// the same hazard stood in a different place in each game: Greymoor's windmill cogs (their root's Animator turns the
/// spikes; probe_own_clock read them 120 to 144 degrees apart at about 23 deg/s) and Dock_16's lava waterfall sets
/// (a Control FSM loop of Wait and ActivateGameObject states from room load; up to 1.2 s apart). The game that comes
/// in later takes the scene host's phase (<see cref="ClockFollow"/>), and a freeze of either game, which moves its own
/// clock alone, has the scene host's phase sent again. The rules here; the game side in ClockFollow.
/// </summary>
internal static class OwnClocks {
    /// <summary>A room word's prefix: "Clock:" then a phase word, or <see cref="Ask"/>.</summary>
    public const string Prefix = "Clock:";

    /// <summary>A game that came in, or froze, asks the scene host's game for its phases.</summary>
    public const string Ask = "?";

    /// <summary>A burst that is not on (its object inactive).</summary>
    public const string Off = "off";

    /// <summary>The scene host's answer to an ask, ahead of its phases: "!" and the ask's own stamp, so the asker
    /// learns the two games' clock offset from that round trip.</summary>
    public const string Pong = "!";

    // a frame that long moves this game's own clocks off the others' (a hitch; the probe's freeze was 1 s)
    private const float FreezeS = 0.25f;
    // (0.7 sounds A) a frame this long holds back a new burst's word a frame (ClockFollow.SendNewBursts): 3 frames at
    // 60 a second, a lava fall's 2 units at its speed
    private const float LongFrameS = 0.05f;
    // apart: a cog more than this share of its cycle off (its cycle is about 15 s: 0.3 s), a loop more than this
    // many seconds into the same state (its states last 0.3 to 2 s)
    private const float CycleNear = 0.02f;
    private const float LoopNearS = 0.1f;
    // a lava fall moves about 40 units a second: a burst more than a frame off is taken (a needless take is harmless)
    private const float BurstNearS = 0.02f;
    // an answer to this game's own ask comes within a round trip; longer allows a lagged one
    private const float AskedS = 2f;
    // a longer round trip is a stalled answer, not the link's time
    private const float MaxLeadS = 0.5f;
    private const float AskAgainS = 0.5f;
    private const float AskForS = 5f;
    private const int PongsWanted = 3;

    public enum Kind { None, Animator, Loop, Burst, Ticker }

    // (object name prefix, kind, the FSM a loop runs on)
    private static readonly (string Name, Kind Kind, string Fsm)[] Kinds = [
        ("Greymoor_windmill_cog", Kind.Animator, ""),
        // (0.7.3, NOTES 3794) the submarines' guns behind the town's attack: one loop of about 25 s, begun at a random
        // place in each game (PlayFromRandomFrameMecanim); 3 of 30 shots fell together
        ("pirate_ship_bg_cannon", Kind.Animator, ""),
        ("Lava_Waterfall Set", Kind.Loop, "Control"),
        // each set's ActivateGameObject turns one on; its Animator plays the fall and DeactivateAfterDelay turns it off
        // 2.4 or 2.5 s later, so one already falling when a loop's phase is taken keeps its own time (probe_own_clock)
        ("Lava_waterfall_hazard", Kind.Burst, ""),
        // Organ_01's steam (0.4 World B, 3c walk: the columns' Damagers up to 27 units apart in 90 of 100 reads): the
        // timer's Control loop of Waits sends STEAM UP/DOWN ANTIC, ON and OFF to the columns; each column's Control
        // only answers them, so a column takes the scene host's state too (a timer jumped mid-cycle sends only its
        // new state's event: a column left on would hurt a whole cycle long)
        ("Exhaust Column Timer", Kind.Loop, "Control"),
        ("Exhaust Column New", Kind.Loop, "Control"),
        // the Understore's steam vents (0.5 World B, UNDERSTORE walk: Under_11's Damagers up to 17.8 units apart in 40
        // to 63 of 65 to 73 reads): each vent's Control is its own loop of Waits; steam_vent_short and _single too
        ("steam_vent", Kind.Loop, "Control"),
        // Song_10's steam (0.5 World A, CITY_OF_SONG walk: the columns' Damagers up to 29 units apart, both orders):
        // Organ_01's shape, its timer's Control loop sending STEAM ON and OFF to the columns ("Steam Column Timer" too)
        ("Steam Column", Kind.Loop, "Control"),
        // (0.7.3) Bay_Ship_07's flame vents: each sequence's TimedTicker lights its vents, one after another at set delays;
        // its Control only plays their sounds
        ("flame vent sequence", Kind.Ticker, ""),
        // (0.7.3) the Bay's sea, with its boats and decks on it: one looped 12 s curve (CurveOffsetAnimation) from each
        // game's own entry. The storm island's rising sea is SeaFollow's: the first match counts
        ("Ocean Parent Hazard", Kind.None, ""),
        ("Ocean Parent", Kind.Ticker, ""),
        ("Ocean Set Parent", Kind.Ticker, ""),  // in it, with the boat: 0.2 more on a curve of its own
    ];

    /// <summary>Which kind of own-clock hazard an object is (a loop by its FSM's name), or None.</summary>
    public static Kind KindOf(string objectName, string fsmName) {
        foreach (var (name, kind, fsm) in Kinds) {
            if (objectName.StartsWith(name, StringComparison.Ordinal) && fsm == fsmName) return kind;
        }

        return Kind.None;
    }

    /// <summary>A phase word: the object's path, its state (an Animator state's hash, or an FSM state's name) and its
    /// place in it (an Animator's normalized time, or a loop's seconds in its state).</summary>
    public static string Word(string path, string state, float value) =>
        path + "|" + state + "|" + value.ToString("R", CultureInfo.InvariantCulture);

    public static bool TryParse(string word, out string path, out string state, out float value) {
        path = state = "";
        value = 0f;
        var last = word.LastIndexOf('|');
        var middle = last > 0 ? word.LastIndexOf('|', last - 1) : -1;
        if (middle <= 0) return false;
        if (!float.TryParse(word.Substring(last + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
        path = word.Substring(0, middle);
        state = word.Substring(middle + 1, last - middle - 1);
        return true;
    }

    /// <summary>Whether this game's phase is far enough off the scene host's to take it: another state, or a cog
    /// more than CycleNear of its cycle off (whole cycles are the same place), or a loop more than LoopNearS off.</summary>
    public static bool Apart(Kind kind, string mineState, float mine, string theirState, float theirs) {
        if (kind == Kind.Burst) {
            // (0.7 looks) a burst off here is not started by a word with no time left: it showed for about a frame
            if (mineState == Off && TryBurst(theirState, out _, out var theirsLeft, out _, out _) && theirsLeft <= 0f) return false;
            if (mineState == Off || theirState == Off) return mineState != theirState;
            if (!TryBurst(mineState, out var mineHash, out var mineLeft, out var mineFlip, out _)
                || !TryBurst(theirState, out var theirHash, out var theirLeft, out var theirFlip, out var length)) return true;
            // its place in its fall as well as its off-timer: a freeze frame steps its Animator, not always its timer (run 6)
            return mineHash != theirHash || mineFlip != theirFlip || Math.Abs(mineLeft - theirLeft) > BurstNearS
                   || Math.Abs(mine - theirs) * length > BurstNearS;
        }

        if (mineState != theirState) return true;
        if (kind == Kind.Animator) {
            var off = Math.Abs((mine - (float)Math.Floor(mine)) - (theirs - (float)Math.Floor(theirs)));
            return Math.Min(off, 1f - off) > CycleNear;
        }

        return Math.Abs(mine - theirs) > LoopNearS;
    }

    /// <summary>Whether a loop's own place is apart from the scene host's: by its state and its Wait's time, or, for a
    /// loop with no Wait in its state (mine null: Organ_01's steam columns, which only the timer's events move), by its
    /// state alone (its time is nothing, so a lead added to it must not count).</summary>
    public static bool LoopApart(string mineState, float? mine, string theirState, float theirs) =>
        mine is null ? mineState != theirState : Apart(Kind.Loop, mineState, mine.Value, theirState, theirs);

    /// <summary>(0.7.3) Whether a followed ticker's place between two ticks (seconds since the last, a tick every delay
    /// seconds) is more than LoopNearS off the scene host's.</summary>
    public static bool TickApart(float mine, float theirs, float delay) {
        var off = Math.Abs(mine - theirs) % delay;
        return Math.Min(off, delay - off) > LoopNearS;
    }

    /// <summary>(0.7.3) How far an airship's shown time goes on in dt seconds, to come to the room's: its loop is a way to and
    /// fro, so the nearer way round it, at half to one and a half its own speed. One that jumps is there at once.</summary>
    public static float ShipStep(float time, float shown, float loop, float dt, bool jumps) {
        var gap = (time - shown) % loop;
        if (gap > loop / 2f) gap -= loop;
        else if (gap < -loop / 2f) gap += loop;
        return jumps ? dt + gap : dt * (1f + Math.Min(Math.Max(gap * 2f, -0.5f), 0.5f));
    }

    /// <summary>(0.7.1 looks, S30) How long a game that is not the scene host waits, from a word age old, to start its
    /// metronome platforms' next swing. The word says the scene host's platforms just went in or out; a platform does
    /// that halfway through a swing one tick (delay) long. From the platforms' own changes, not their ticker: each swing
    /// starts a frame or so after the last ends, so they slip behind it (1.54 s a swing for its 1.5 s tick).</summary>
    public static float SwingIn(float delay, float age) =>
        Math.Max(delay * (1f - SwingShare / 2f) - age, 0f);

    /// <summary>Whether a follower starts its next swing: its platforms stand as the scene host's did (same) and changed at
    /// most MostLate behind them. A swing can't be cut short under a player, so one further behind gains only 0.08 s a
    /// swing (0.57 s behind took over 9 s); it waits a swing out instead, as one that stands the other way does.</summary>
    public static bool Swings(bool same, float late) => same && late <= MostLate;

    private const float MostLate = 0.3f;

    /// <summary>The share of a tick a followed swing lasts, so it is over when the scene host's next one starts even on a
    /// slower PC; the platform then waits for it.</summary>
    public const float SwingShare = 0.95f;

    /// <summary>Whether a ticker ticks by itself: in the scene host's game, or with no word from it for two and a half ticks
    /// (a platform must not stand still for good).</summary>
    public static bool TicksAlone(bool sceneHost, float sinceWord, float delay) =>
        sceneHost || sinceWord > 2.5f * delay;

    /// <summary>A burst's state: "off", or its Animator state's hash, its off-timer's seconds left, its flip (see
    /// <see cref="FlipOf"/>) and its Animator state's length in seconds.</summary>
    public static string BurstState(bool on, int hash, float timer, int flip, float length) =>
        on ? string.Join("/", hash.ToString(CultureInfo.InvariantCulture), timer.ToString("R", CultureInfo.InvariantCulture),
                         flip.ToString(CultureInfo.InvariantCulture), length.ToString("R", CultureInfo.InvariantCulture)) : Off;

    public static bool TryBurst(string state, out int hash, out float timer, out int flip, out float length) {
        hash = flip = 0;
        timer = length = 0f;
        var parts = state.Split('/');
        return parts.Length == 4
               && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out hash)
               && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out timer)
               && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out flip)
               && float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out length);
    }

    /// <summary>Whether a game takes a phase word: only a game that is not the scene host (0.7 looks: one that asked a
    /// moment ago took them too, so the first-in scene host, asking while alone, took a newcomer's own words as its clock;
    /// a newcomer that still counts itself the scene host asks again until a pong comes).</summary>
    public static bool Takes(bool sceneHost) => !sceneHost;

    /// <summary>(0.7 looks, NOTES 2090 and 2091) Whether a newcomer has its answer: PongsWanted of the scene host's pongs
    /// (each comes with its phases; the quickest round trip sets the clock offset). A first ask can reach the server
    /// before the newcomer's own entry and its answer is then dropped; a first pong can come late (a resend).</summary>
    public static bool Answered(int pongs) => pongs >= PongsWanted;

    /// <summary>Whether a game's asks are over (AskForS after it came in) short of PongsWanted pongs: it is then left with
    /// the phase words it takes, aged by its quickest pong's clock offset, or with none by its first answer's half round
    /// trip.</summary>
    public static bool NoAnswer(int pongs, float sinceEntry) => !Answered(pongs) && sinceEntry > AskForS;

    /// <summary>(0.7 looks, NOTES 2091) Whether a pong's round trip is quicker than the one the clock offset came from (and
    /// is a pong to an ask from this room): a slow first pong's offset is kept only until a quicker one comes. One of 0 was asked and
    /// answered inside one long frame, whose clock stands still: it tells nothing (0.7.3's gate, NOTES 3933: 0.24 s off).</summary>
    public static bool Quicker(float roundTrip, float best) => roundTrip > 0f && roundTrip < best;

    /// <summary>A burst's mirroring (RandomlyFlipScale flips one at random as it comes on, in each game alone): 1 when
    /// its x scale is below 0, plus 2 when its y scale is.</summary>
    public static int FlipOf(float scaleX, float scaleY) => (scaleX < 0f ? 1 : 0) + (scaleY < 0f ? 2 : 0);

    /// <summary>The scene host's phase as it is now: its word moved ahead by the lead (a cog by lead/cycleLength of its
    /// cycle, a loop's wait by lead, a burst's fall by lead/its length and its off-timer back by lead). Compared and
    /// taken this way: compared as sent, a hazard one lead behind read as near (own_clock under 50 ms lag).</summary>
    public static (string State, float Value) Ahead(Kind kind, string state, float value, float lead, float cycleLength) {
        if (kind is Kind.Loop or Kind.Ticker) return (state, value + lead);
        if (kind == Kind.Animator) return (state, value + (cycleLength > 0f ? lead / cycleLength : 0f));
        if (kind != Kind.Burst || !TryBurst(state, out var hash, out var left, out var flip, out var length)) return (state, value);
        return (BurstState(true, hash, left - lead, flip, length), value + (length > 0f ? lead / length : 0f));
    }

    /// <summary>A word with its sender's frame time in front: "12.5@word".</summary>
    public static string Stamp(float at, string word) => at.ToString("R", CultureInfo.InvariantCulture) + "@" + word;

    /// <summary>A word and its sender's frame time; an unstamped word's time is NaN.</summary>
    public static bool TryStamp(string text, out float at, out string word) {
        at = float.NaN;
        word = text;
        var mark = text.IndexOf('@');
        if (mark < 0) return true;
        if (!float.TryParse(text.Substring(0, mark), NumberStyles.Float, CultureInfo.InvariantCulture, out at)) return false;
        word = text.Substring(mark + 1);
        return true;
    }

    /// <summary>The other game's clock minus this game's, from an ask sent at askedAt, its pong landing at
    /// answeredAt and stamped theirAt (the pong sent halfway through the round trip).</summary>
    public static float Offset(float askedAt, float answeredAt, float theirAt) => theirAt - (askedAt + answeredAt) / 2f;

    /// <summary>How old a word stamped theirAt is as it lands at receivedAt, by the clock offset (at most
    /// MaxLeadS).</summary>
    public static float Age(float receivedAt, float theirAt, float offset) =>
        Math.Min(Math.Max(Uncut(receivedAt, theirAt, offset), 0f), MaxLeadS);

    /// <summary>(0.7.1, NOTES 2945) The same age uncut. Below 0 the word is newer than this game's frame, whose clock stands
    /// at its start: a frame that hitched before it heard the word. Taken then, at age 0, the next frame steps the phase by
    /// the whole hitch (a lava fall up to 1.84 units ahead at 120 ms); it waits for that frame's clock instead.</summary>
    public static float Uncut(float receivedAt, float theirAt, float offset) => receivedAt - (theirAt - offset);

    /// <summary>How far ahead to set a phase taken: half the round trip of this game's last ask (a phase word is that
    /// old when it lands; a lava fall moves about 40 units a second), at most MaxLeadS.</summary>
    public static float Lead(float roundTrip) => Math.Min(Math.Max(roundTrip / 2f, 0f), MaxLeadS);

    /// <summary>Whether a game that came in asks again: no answer yet, its last ask AskAgainS ago, and still within
    /// AskForS of coming in (an answer in a room's first moments can be lost; run 3 of own_clock).</summary>
    public static bool AsksAgain(bool answered, float sinceEntry, float sinceAsk) =>
        !answered && sinceAsk >= AskAgainS && sinceEntry <= AskForS;

    /// <summary>Whether a frame this long moved this game's own clocks off the others'.</summary>
    public static bool Froze(float frameGap) => frameGap >= FreezeS;

    /// <summary>(0.7 sounds A) Whether a frame this long leaves a burst's word, read before its Animator and off-timer
    /// step the frame, too far behind its own fall to send (a test PC's 177 ms hitch: 2 units of lava apart).</summary>
    public static bool LongFrame(float frameGap) => frameGap >= LongFrameS;

    /// <summary>(0.7.1 sounds A, NOTES 3123) Whether the scene host's tell of every phase (its answer to an ask, a
    /// re-tell after a freeze) waits for the next frame. On a long frame (LongFrame, under the freeze's FreezeS) the
    /// phases, read in its Update before that frame's Animators and loop waits step it, are the frame's length behind
    /// their stamp, and the other game's lava, steam or cog would stand that far behind until the next word. Held once: a
    /// frame after a held one tells, however long.</summary>
    public static bool HoldsTell(float frameGap, bool heldLastFrame) => !heldLastFrame && LongFrame(frameGap);
}

/// <summary>(0.7 looks, NOTES 2170) The newest sender stamp of each own-clock path's phase words this game received from
/// the scene host this room: a word older than it is one the network dropped and re-sent after a newer one (own_clock's
/// third case: a lava burst's "off" landed 0.27 s late, after its next "on", and the copy went dark for the burst). The
/// stamps are one sender's clock: cleared at room entry and when the scene host changes, and a word more than NewClockS
/// older is taken as another game's clock (a game that sees the scene host pass between two others gets no event).</summary>
public sealed class NewestStamps {
    public const float NewClockS = 1f;
    private readonly System.Collections.Generic.Dictionary<string, float> _newest = new();

    public void Clear() => _newest.Clear();

    /// <summary>Whether a word stamped sentAt for path is older than the newest this game received for it (newest then
    /// says by how much); a newer or equal one is kept as the newest. An unstamped word (NaN) is never older.</summary>
    public bool Older(string path, float sentAt, out float newest) {
        newest = sentAt;
        if (float.IsNaN(sentAt)) return false;
        if (_newest.TryGetValue(path, out var had) && sentAt < had) {
            if (had - sentAt <= NewClockS) {
                newest = had;
                return true;
            }

            _newest.Clear();  // another game's clock: the scene host changed with no word of it here
        }

        _newest[path] = sentAt;
        return false;
    }
}
