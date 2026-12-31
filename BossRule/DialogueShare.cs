using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BossRule;

/// <summary>
/// (coop) One page of a talk in the talker's game: the talker's name, their talk's number (a talk opened again is a new
/// one), the page (DialogueBox's line index; <see cref="DialogueShare.EndPage"/> once the talk ends), the speaker's name
/// and the text as language keys (each game looks them up in its own language; an empty TextSheet means TextKey is the
/// game's own words, from a talk that had no key), and where the NPC stands. (0.7.1) Voice: the name of the voice table
/// the talker's game played the line from (NPCSpeakingAudio), "" when it played none; Clip: the clip it picked, of the NPC's or (a player
/// line) of the hero's voice.
/// </summary>
internal record DialoguePage(string Talker, int Talk, int Page, string SpeakerSheet, string SpeakerKey, string TextSheet,
    string TextKey, string Scene, float NpcX, float NpcY, string Voice = "", string Clip = "");

/// <summary>
/// (coop) A quest taken or finished in the talker's game; QuestKey is the quest's asset name. (0.3.22) Where the talker
/// stood: in the watcher's room and view it shows as the game's own message, as a find does (rule A4). (0.7.1) Progress:
/// neither, the wish moved on by a kill or a story step (a find has its own <see cref="FoundNote"/>).
/// </summary>
internal record QuestNote(string Talker, string QuestKey, bool Done, string Scene, float X, float Y,
    bool Progress = false);

/// <summary>
/// (coop, 0.3.21) An item a wish counts, found in the finder's game (CollectableItem.Collect): the finder's name, the
/// item's and the wish's asset names, the wish's count of it and the count it needs, the finder's amount after, and
/// where the finder stood. The other players see the game's own message when the finder is in their room and view, else
/// a chat line (2026-11-10: as the shared dialogue).
/// </summary>
internal record FoundNote(string Finder, string ItemKey, string QuestKey, int Count, int Needed, int Amount, string Scene,
    float X, float Y);

/// <summary>
/// (0.4 World B) A rosary set taken from a saved world pickup in the taker's game: the taker's name, the item's asset name
/// and the room. Each other game pays its player one (QuestRewards.PaysOthersPickup).
/// </summary>
internal record TakenNote(string Taker, string ItemKey, string Scene);

/// <summary>(0.7.4) An achievement the sender's game awarded, for a thing the group shares (Achievements).</summary>
internal record EarnedNote(string Key);

/// <summary>
/// (0.7.1 sounds B; known-differences row 10) A sound a talk's own script plays at its NPC (the Wood Witch's roots,
/// Lace's voice at the Blasted Bridge, in the Citadel and the Abyss): only the talker's game runs that script, so it
/// sends the clip's name and place, and the other games in that room play the same clip there.
/// </summary>
internal record TalkSound(string Scene, string Clip, float Volume, float X, float Y);

/// <summary>
/// (0.7.1 sounds B; known-differences row 107) A player's hero splashed into ("in", or "big" for a hard landing or a down
/// attack) or out of ("out") a pool: the pool reacts to its own game's hero alone (SurfaceWaterRegion.OnTriggerEnter2D), so
/// that game sends the pool's path, and the other games in that room splash the same pool at that player's copy. X and Y
/// are the splash's place on the hero (DoSplashIn's localPosition, DoSplashOut's effectsOffset).
/// </summary>
internal record HeroSplash(string Player, string Scene, string Region, string Kind, float X, float Y);

internal enum Where { Screen, Chat }

/// <summary>The watcher's camera view in world units.</summary>
internal readonly record struct View(float MinX, float MinY, float MaxX, float MaxY) {
    public bool Contains(float x, float y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
}

/// <summary>
/// (coop) A friend's NPC talk on the other players' screens (2026-11-07): the message as one string, and
/// where the watcher's game shows each page. Unity-free.
/// </summary>
internal static class DialogueShare {
    /// <summary>(row 107) A shake is muted only when it is the very shake of the pool whose received splash runs
    /// (HeroSplashes): a boss slam in the same moment still plays.</summary>
    internal static bool SplashShakeMuted(object? shake, object? takingShake) =>
        takingShake != null && ReferenceEquals(shake, takingShake);

    public const int EndPage = -1;
    private const char Sep = '\u001f';
    private static readonly Regex Tags = new("<[^>]*>");

    public static string Encode(DialoguePage p) => string.Join(Sep.ToString(), "P", p.Talker, Num(p.Talk), Num(p.Page),
        p.SpeakerSheet, p.SpeakerKey, p.TextSheet, p.TextKey, p.Scene, Num(p.NpcX), Num(p.NpcY), p.Voice, p.Clip);

    public static string Encode(QuestNote n) => string.Join(Sep.ToString(), "Q", n.Talker, n.QuestKey, n.Progress ? "2" : n.Done ? "1" : "0",
        n.Scene, Num(n.X), Num(n.Y));

    public static string Encode(FoundNote n) => string.Join(Sep.ToString(), "F", n.Finder, n.ItemKey, n.QuestKey,
        Num(n.Count), Num(n.Needed), Num(n.Amount), n.Scene, Num(n.X), Num(n.Y));

    public static string Encode(TakenNote n) => string.Join(Sep.ToString(), "R", n.Taker, n.ItemKey, n.Scene);

    public static string Encode(EarnedNote n) => "A" + Sep + n.Key;

    public static string Encode(HeroSplash s) => string.Join(Sep.ToString(), "W", s.Player, s.Scene, s.Region, s.Kind, Num(s.X), Num(s.Y));

    public static string Encode(TalkSound s) => string.Join(Sep.ToString(), "S", s.Scene, s.Clip, Num(s.Volume), Num(s.X), Num(s.Y));

    /// <summary>(0.7.1 sounds B, World) Whether a sound a script plays goes out as part of its talk: its state runs a page
    /// of the talk, or stands between two with the box still open (Lace's reply in the Citadel). Not an enemy's (its copy
    /// plays its own); not one at the talker's own hero (its copy shows the hero's moves), but a voice table's there is the
    /// NPC's line (the Flea Games host's last one).</summary>
    public static bool TalkSoundGoes(bool pageInState, bool boxOpen, bool enemys, bool atOwnHero, bool fromTable) =>
        (pageInState || boxOpen) && !enemys && (!atOwnHero || fromTable);

    /// <summary>(0.7.1 sounds B, NOTES 3220) Whether a sound is Lace's voice just before or after a talk: a "Lace_" clip of
    /// a script that has a talk, not an enemy's (her fights' copies play their own). Her laugh as she leaves the Blasted
    /// Bridge, as she comes to the Citadel and as she fades in the Abyss played in the talker's game alone.</summary>
    public static bool LaceLaughGoes(string clip, bool scriptTalks, bool enemys) =>
        clip.StartsWith("Lace_", StringComparison.Ordinal) && scriptTalks && !enemys && SharesLaughs();

    /// <summary>The switch the twin skips: her voice outside a talk stays in the talker's game, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SharesLaughs() => true;

    /// <summary>In the talker's room only; how far it carries is the game's own.</summary>
    public static bool PlaysTalkSound(TalkSound s, string myScene) => s.Scene == myScene && PlaysTalkSounds();

    /// <summary>The switch shared_dialogue's +script twin skips: a received talk sound plays nothing.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PlaysTalkSounds() => true;

    /// <summary>A <see cref="DialoguePage"/>, <see cref="QuestNote"/>, <see cref="FoundNote"/> or <see cref="TakenNote"/>; null
    /// for anything else.</summary>
    public static object? Decode(string text) {
        var f = text.Split(Sep);
        if (f[0] == "Q" && f.Length == 7 && f[3] is "0" or "1" or "2") {
            return float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var qx)
                   && float.TryParse(f[6], NumberStyles.Float, CultureInfo.InvariantCulture, out var qy)
                ? new QuestNote(f[1], f[2], f[3] == "1", f[4], qx, qy, f[3] == "2")
                : null;
        }
        if (f[0] == "A" && f.Length == 2) return new EarnedNote(f[1]);
        if (f[0] == "R" && f.Length == 4) return new TakenNote(f[1], f[2], f[3]);
        if (f[0] == "W" && f.Length == 7 && f[4] is "in" or "big" or "out") {
            return float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var wx)
                   && float.TryParse(f[6], NumberStyles.Float, CultureInfo.InvariantCulture, out var wy)
                ? new HeroSplash(f[1], f[2], f[3], f[4], wx, wy)
                : null;
        }
        if (f[0] == "S" && f.Length == 6) {
            return float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
                   && float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var sx)
                   && float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var sy)
                ? new TalkSound(f[1], f[2], volume, sx, sy)
                : null;
        }
        if (f[0] == "F" && f.Length == 10) {
            return int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
                   && int.TryParse(f[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var needed)
                   && int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount)
                   && float.TryParse(f[8], NumberStyles.Float, CultureInfo.InvariantCulture, out var fx)
                   && float.TryParse(f[9], NumberStyles.Float, CultureInfo.InvariantCulture, out var fy)
                ? new FoundNote(f[1], f[2], f[3], count, needed, amount, f[7], fx, fy)
                : null;
        }

        if (f[0] != "P" || f.Length != 13) return null;
        if (!int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var talk)
            || !int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var page)
            || !float.TryParse(f[9], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !float.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return null;
        return new DialoguePage(f[1], talk, page, f[4], f[5], f[6], f[7], f[8], x, y, f[11], f[12]);
    }

    /// <summary>On the watcher's screen only when nothing keeps them busy and the NPC is in their room and view.</summary>
    public static Where Route(DialoguePage page, string myScene, View myView, bool busy) =>
        !busy && page.Scene == myScene && myView.Contains(page.NpcX, page.NpcY) ? Where.Screen : Where.Chat;

    /// <summary>
    /// (0.7 sounds B) Whether a received line plays the hero's talk voice here: the talker's own line (the game alone
    /// plays it through HeroTalkAnimation) in a talk in this player's room, on the screen or as a chat line. Lace's
    /// LACE_MEET_3, the host's Hornet's reply, played talk7 in the host's game and nothing in the friend's
    /// (hits-retake 2026-12-10_013653-sweep-pair5). (0.7.1) Clip is "" where the talker's game played none: it skips a
    /// second player line in a row.
    /// </summary>
    public static bool HeroVoice(DialoguePage page, bool isPlayer, string myScene) => isPlayer && page.Clip != "" && page.Scene == myScene && PlaysHeroVoice();


    /// <summary>
    /// (0.7.1 sounds B) Whether a received line plays its speaker's voice here: the talker's game played one, in this
    /// player's room. Not in this player's own talk, where this game's own NPC speaks. A voice an NPC's FSM plays itself
    /// (Lace's) is no page's voice, so a copy that plays it is never doubled.
    /// </summary>
    public static bool NpcVoice(DialoguePage page, string myScene, bool ownTalk) =>
        page.Voice != "" && page.Scene == myScene && !ownTalk && PlaysNpcVoice();

    /// <summary>
    /// (0.7.1 sounds B, NOTES 3220) The table a received player line's clip is in: the hero's usual one, else a loaded one
    /// that holds it. A talk can give the hero another for a line (Lace's in the Citadel: Retort Hornet Voice); the other
    /// games looked in the usual one alone and played a line of its instead.
    /// </summary>
    public static T HeroTable<T>(T usual, Func<IEnumerable<T>> loaded, Func<T, bool> holds) where T : class =>
        holds(usual) || !FindsRetorts() ? usual : loaded().FirstOrDefault(holds) ?? usual;

    /// <summary>The switch the twin skips: the usual table alone, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool FindsRetorts() => true;

    /// <summary>The switch shared_dialogue's voice twin skips: a received line of an NPC's plays no voice, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PlaysNpcVoice() => true;

    /// <summary>The switch the talk voice twin skips: a received player line plays no voice, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PlaysHeroVoice() => true;

    /// <summary>"Speaker: words" (just the words when the speaker has no name), text tags and line breaks out.</summary>
    public static string ChatLine(string speaker, string words) {
        var plain = Plain(words);
        return speaker == "" ? plain : $"{speaker}: {plain}";
    }

    /// <summary>On the watcher's screen only when nothing keeps them busy and the finder is in their room and view.</summary>
    public static Where Route(FoundNote note, string myScene, View myView, bool busy) =>
        !busy && note.Scene == myScene && myView.Contains(note.X, note.Y) ? Where.Screen : Where.Chat;

    /// <summary>"Ann found Rock Roller Item (Rock Rollers 3/3)".</summary>
    public static string FoundLine(string finder, string item, string quest, int count, int needed) =>
        $"{finder} found {Plain(item)} ({Plain(quest)} {count}/{needed})";

    public static string QuestLine(string talker, string quest, bool done, bool progress = false) => 
        $"{talker} {(progress ? "made progress on" : done ? "finished" : "took")} {quest}";

    /// <summary>On the watcher's screen only when nothing keeps them busy and the talker is in their room and view.</summary>
    public static Where Route(QuestNote note, string myScene, View myView, bool busy) =>
        !busy && note.Scene == myScene && myView.Contains(note.X, note.Y) ? Where.Screen : Where.Chat;

    /// <summary>A delivery's accept on the other players' screens: who carries it (rule A1: the player who took it).</summary>
    public static string CarrierLine(string carrier, string quest) => $"{carrier} carries the delivery for {quest}";

    /// <summary>A delivery's quest book entry in another player's game: its text, then who carries it.</summary>
    public static string CarriedBy(string description, string carrier) => $"{description}\n\nCarried by {carrier}.";

    /// <summary>The text with its rich-text tags out and its lines joined.</summary>
    public static string Plain(string words) =>
        Regex.Replace(Tags.Replace(words, ""), @"\s*\n\s*", " ").Trim();

    private static string Num(int v) => v.ToString(CultureInfo.InvariantCulture);

    private static string Num(float v) => v.ToString("R", CultureInfo.InvariantCulture);
}

/// <summary>
/// (coop) The watcher's side of each talker's talk: drops a page already taken (a resend, or a page shown twice), and once
/// one of a talk's pages went to the chat, sends the rest of that talk there too (a watcher who walked out of view).
/// </summary>
internal class DialogueWatch {
    private readonly Dictionary<string, (int Talk, int Page, bool Chat)> _last = new();

    /// <summary>Where this page shows; null to drop it.</summary>
    public Where? Take(DialoguePage page, string myScene, View myView, bool busy) {
        var known = _last.TryGetValue(page.Talker, out var last) && last.Talk == page.Talk;
        if (known && page.Page <= last.Page) return null;
        var where = known && last.Chat ? Where.Chat : DialogueShare.Route(page, myScene, myView, busy);
        _last[page.Talker] = (page.Talk, page.Page, where == Where.Chat);
        return where;
    }
}
