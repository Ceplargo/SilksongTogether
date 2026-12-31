using System;
using System.Linq;
using TeamCherry.Localization;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (coop) The watcher's side of a friend's talk (2026-11-07): each page looked up in this game's own language
/// and shown in the box (DialogueOverlay) when the NPC is in this player's room and camera view and nothing keeps them
/// busy, else as a chat line "NPC: words"; a quest line "Ann took X" or "Ann finished X".
/// </summary>
internal static class DialogueChat {
    /// <summary>SSMP's chat box; set by the client add-on.</summary>
    public static Action<string>? AddMessage;

    private static DialogueWatch _watch = new();

    public static void Reset() {
        _watch = new DialogueWatch();
        DialogueHooks.Updates = new QuestUpdates();
        DialogueOverlay.Clear();
    }

    public static void Received(string body) {
        switch (DialogueShare.Decode(body)) {
            case QuestNote note:
                TakeQuest(note);
                // (0.3.22, rule A2) another player's hand-in pays this player its money or rosary set reward too
                if (note.Done) QuestRewards.Received(note.QuestKey);
                break;
            case FoundNote found:
                TakeFind(found);
                break;
            case HeroSplash splash:
                HeroSplashes.Take(splash);
                break;
            case TalkSound sound:
                TakeSound(sound);
                break;
            case TakenNote taken:
                // (0.4 World B) another player's rosary set from a saved world pickup pays this player one too
                QuestRewards.Taken(taken);
                break;
            case EarnedNote earned:
                Achievements.Take(earned);
                break;
            case DialoguePage { Page: DialogueShare.EndPage } end:
                DialogueOverlay.End(end.Talker, end.Talk);
                break;
            case DialoguePage page:
                Take(page);
                break;
            default:
                Debug.LogWarning($"[BossRule] A dialogue message it cannot read: {body.Length} characters");
                break;
        }
    }

    private static void Take(DialoguePage page) {
        if (GameManager.SilentInstance is not { } gm) return;
        var (view, busy) = (MyView(), BusyWhy(gm));
        var where = _watch.Take(page, gm.sceneName, view, busy != "");
        if (where == null) return;

        var text = page.TextSheet == "" ? page.TextKey : new LocalisedString(page.TextSheet, page.TextKey).ToString(false);
        var lines = DialogueBox.ParseTextForDialogueLines(text);
        if (page.Page >= lines.Count) {
            Debug.LogWarning($"[BossRule] {page.TextSheet}/{page.TextKey} has {lines.Count} pages here, not page {page.Page}");
            return;
        }

        var line = lines[page.Page];
        var speaker = line.IsPlayer ? page.Talker
            : page.SpeakerKey == "" ? "" : new LocalisedString(page.SpeakerSheet, page.SpeakerKey).ToString(false);
        Debug.Log($"[BossRule] Dialogue received: {page.Talker}'s talk {page.Talk} page {page.Page} " +
                  $"{page.TextSheet}/{page.TextKey} to the {where} (here {gm.sceneName}, view {view}, NPC at " +
                  $"{page.NpcX:0.#}, {page.NpcY:0.#} in {page.Scene}{(busy == "" ? "" : ", busy: " + busy)})");
        DialogueOverlay.Took(where.Value, page, speaker, DialogueShare.Plain(line.Text));
        if (DialogueShare.HeroVoice(page, line.IsPlayer, gm.sceneName) && HeroTalkAnimation.TalkAudioTable is { } voice) {
            // (0.7 sounds B) the talker's Hornet speaks here too, at the talk's NPC (the talker stands by it)
            VoiceClip.Play(DialogueShare.HeroTable(voice, Resources.FindObjectsOfTypeAll<RandomAudioClipTable>, t => VoiceClip.Find(t, page.Clip) != null),
                page.Clip, new Vector3(page.NpcX, page.NpcY));
            Debug.Log($"[BossRule] Dialogue voice played: {page.Talker}'s line, talk {page.Talk} page {page.Page}");
        }

        if (DialogueShare.NpcVoice(page, gm.sceneName, DialogueOverlay.OwnTalk())) {
            // (0.7.1 sounds B) the NPC speaks here too, where it stands in the talker's game
            var table = GreetingFollow.FindTable(page.Voice);
            if (table != null) VoiceClip.Play(table, page.Clip, new Vector3(page.NpcX, page.NpcY));
            Debug.Log($"[BossRule] Dialogue voice {(table != null ? "played" : "not loaded here")}: {page.Voice}, talk {page.Talk} page {page.Page}");
        }

        if (where == Where.Screen) {
            DialogueOverlay.Show(page, line);
        } else {
            DialogueOverlay.End(page.Talker, page.Talk);
            Chat(DialogueShare.ChatLine(speaker, line.Text));
        }
    }

    /// <summary>(0.7.1 sounds B) A sound another player's talk played at its NPC, here too when this player is in that room.</summary>
    private static void TakeSound(TalkSound sound) {
        if (GameManager.SilentInstance is not { } gm || !DialogueShare.PlaysTalkSound(sound, gm.sceneName)) return;
        // shortcut: a whole-game search for the clip, once a talk sound (a few a talk); a cache if talks ever send many
        var clip = Array.Find(Resources.FindObjectsOfTypeAll<AudioClip>(), c => c.name == sound.Clip);
        // shortcut: pitch 1 and the default player, as every talk sound in the room dumps has (known-differences row 10)
        if (clip != null) new AudioEvent { Clip = clip, PitchMin = 1f, PitchMax = 1f, Volume = sound.Volume }.SpawnAndPlayOneShot(new Vector3(sound.X, sound.Y));
        Debug.Log($"[BossRule] Talk sound {(clip != null ? "played" : "not loaded here")}: {sound.Clip} at {sound.X:0.#}, {sound.Y:0.#}");
    }

    /// <summary>
    /// (coop, 0.3.21) Another player's find of an item a wish counts: in this player's room and view (and nothing keeping
    /// them busy), the game's own message and the wish's update once the find's amount has arrived here (SSMP's
    /// Collectables sync), as CollectableItem.Collect shows them; else the chat line "Ann found Rock Roller Item (Rock
    /// Rollers 3/3)". Only shown: it stops no one.
    /// </summary>
    private static void TakeFind(FoundNote found) {
        if (!ShowsFinds() || GameManager.SilentInstance is not { } gm) return;
        var (view, busy) = (MyView(), BusyWhy(gm));
        var where = DialogueShare.Route(found, gm.sceneName, view, busy != "");
        var item = CollectableItemManager.GetItemByName(found.ItemKey);
        Debug.Log($"[BossRule] Find received: {found.Finder}'s {found.ItemKey} for {found.QuestKey} to the {where} (here " +
                  $"{gm.sceneName}, view {view}, finder at {found.X:0.#}, {found.Y:0.#} in {found.Scene}" +
                  $"{(busy == "" ? "" : ", busy: " + busy)})");
        if (where == Where.Screen && item != null) {
            gm.StartCoroutine(ShowFind(item, found.Amount));
        } else {
            var name = item != null ? item.GetDisplayName(CollectableItem.ReadSource.GetPopup) : found.ItemKey;
            Chat(DialogueShare.FoundLine(found.Finder, name, QuestName(found.QuestKey), found.Count, found.Needed));
        }
    }

    /// <summary>
    /// (0.3.22, rule A4) Another player's quest taken or finished: in this player's room and view (and nothing keeping
    /// them busy), the game's own accepted or completed message, as a find shows; else 0.3.21's chat line "Ann took X".
    /// A delivery's accept also names its carrier (rule A1: the player who took it). It never holds this player
    /// (<see cref="PassBy"/>).
    /// </summary>
    private static void TakeQuest(QuestNote note) {
        if (note.Progress) {
            TakeProgress(note);
            return;
        }

        var quest = QuestManager.GetQuest(note.QuestKey) as FullQuestBase;
        // (0.7.2) this game's own script just took or finished it too, and showed it
        var shows = DialogueHooks.Updates.Shows(QuestUpdates.Change(note.QuestKey, note.Done), theirs: true, Time.unscaledTime);
        var where = Where.Chat;
        if (ShowsQuestMessages() && quest != null && GameManager.SilentInstance is { } gm) {
            var (view, busy) = (MyView(), BusyWhy(gm));
            where = DialogueShare.Route(note, gm.sceneName, view, busy != "");
            Debug.Log($"[BossRule] Quest received: {note.Talker}'s {note.QuestKey} {(note.Done ? "finished" : "taken")} to " +
                      $"the {where} (here {gm.sceneName}, view {view}, talker at {note.X:0.#}, {note.Y:0.#} in {note.Scene}" +
                      $"{(busy == "" ? "" : ", busy: " + busy)}{(shows ? "" : ", already shown here")})");
        }

        // (0.7.2) the game has one object for each full-screen message: a second quest shown on this player's own, still up,
        // would take its picture, and PassBy would close it
        if (where == Where.Screen && KeepsOwnUp() && WishMessageUp()) where = Where.Chat;
        if (!shows) {
        } else if (where == Where.Screen) {
            // the quest's own message: a main quest and one that goes on from another show a small popup, not the prompt
            if (note.Done) quest!.ShowQuestCompleted(null);
            else quest!.ShowQuestAccepted(null, quest.previousQuestStep && quest.previousQuestStep.IsAccepted);
            var manager = QuestManager.Instance;
            var prompt = note.Done ? manager.spawnedQuestFinishedSequence : manager.spawnedQuestAcceptedSequence;
            if (prompt && prompt.activeSelf && LetsGo()) manager.StartCoroutine(PassBy(prompt));
        } else {
            Chat(DialogueShare.QuestLine(note.Talker, QuestName(note.QuestKey), note.Done));
        }

        if (!note.Done && quest != null && quest.Targets.Any(t => t.Counter is DeliveryQuestItem)) {
            Chat(DialogueShare.CarrierLine(note.Talker, QuestName(note.QuestKey)));
        }
    }

    /// <summary>
    /// (0.7.2) Another player's Wish Promised or Wish Granted, a full-screen message, goes by itself: its script blocks
    /// the hero's input until a press (NOTES 3240), so the block is taken off, and the press is made for this player once
    /// it waits for one.
    /// </summary>
    private static System.Collections.IEnumerator PassBy(GameObject prompt) {
        var fsm = prompt.GetComponent<PlayMakerFSM>();
        while (prompt && prompt.activeSelf) {
            if (HeroController.SilentInstance is { } hero) hero.RemoveInputBlocker(prompt);
            if (fsm != null && fsm.ActiveStateName == "Wait for Input") fsm.SendEvent("PRESS");
            yield return null;
        }
    }

    private static bool WishMessageUp() =>
        QuestManager.Instance is { } manager && manager &&
        (manager.spawnedQuestAcceptedSequence && manager.spawnedQuestAcceptedSequence.activeSelf ||
         manager.spawnedQuestFinishedSequence && manager.spawnedQuestFinishedSequence.activeSelf);

    /// <summary>Whether a wish message already up stays as it is. Not inlined: quest_messages+own skips it.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool KeepsOwnUp() => true;

    /// <summary>Whether another player's wish message lets this player go. Not inlined: quest_messages+held skips it.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LetsGo() => true;

    /// <summary>
    /// (0.7.1) Another player's kill or story step moved a wish on: as <see cref="TakeQuest"/> shows one, unless this game
    /// just showed the same (a kill both games count).
    /// </summary>
    private static void TakeProgress(QuestNote note) {
        if (!ShowsQuestMessages() || GameManager.SilentInstance is not { } gm ||
            !DialogueHooks.Updates.Shows(note.QuestKey, theirs: true, Time.unscaledTime)) return;
        var quest = FindQuest(note.QuestKey);
        var where = DialogueShare.Route(note, gm.sceneName, MyView(), BusyWhy(gm) != "");
        Debug.Log($"[BossRule] Quest received: {note.Talker}'s {note.QuestKey} moved on to the {where}");
        if (where == Where.Screen && quest != null) {
            DialogueHooks.ShowsTheirs = true;
            try {
                QuestManager.ShowQuestUpdatedStandalone(quest);
            } finally {
                DialogueHooks.ShowsTheirs = false;
            }
        } else {
            Chat(DialogueShare.QuestLine(note.Talker, quest != null ? quest.DisplayName.ToString(false) : note.QuestKey, false, true));
        }
    }

    /// <summary>A wish, or a main quest's part (those are only on their main quest).</summary>
    private static BasicQuestBase? FindQuest(string name) {
        foreach (var quest in QuestManager.GetAllQuests()) {
            if (quest.name == name) return quest;
            if (quest is not MainQuest main) continue;
            foreach (var first in main.SubQuests) {
                for (var part = first; part; part = part.GetNext()) {
                    if (part.name == name) return part;
                }
            }
        }

        return null;
    }

    /// <summary>Whether another player's quest shows here as the game's message. Not inlined: quest_messages' twin skips it.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ShowsQuestMessages() => true;

    private static System.Collections.IEnumerator ShowFind(CollectableItem item, int amount) {
        var until = Time.unscaledTime + 3f;  // the amount comes by SSMP's save sync, a moment after
        while (item.CollectedAmount < amount && Time.unscaledTime < until) yield return null;
        var message = CollectableUIMsg.Spawn(item, item.IsAtMax() ? GlobalSettings.UI.MaxItemsTextColor : Color.white);
        DialogueHooks.ShowsTheirs = true;  // with no message up it shows alone: never sent back
        try {
            QuestManager.MaybeShowQuestUpdated(item, message);
        } finally {
            DialogueHooks.ShowsTheirs = false;
        }
    }

    /// <summary>Whether another player's find shows here at all. Not inlined: wish_message's twin skips it.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ShowsFinds() => true;

    private static void Chat(string line) {
        Debug.Log($"[BossRule] Dialogue chat line: {line}");
        AddMessage?.Invoke(line);
    }

    private static string QuestName(string key) {
        var quest = QuestManager.GetQuest(key);
        return quest != null ? quest.DisplayName.ToString(false) : key;
    }

    /// <summary>
    /// What keeps this player busy, or "": a menu, a cutscene, their own talk, a hold on their hero, or a boss fight in
    /// their room.
    /// </summary>
    private static string BusyWhy(GameManager gm) =>
        gm.isPaused ? "paused"
        : gm.GameState != GlobalEnums.GameState.PLAYING ? gm.GameState.ToString()
        : HeroController.SilentInstance is not { } hero ? "no hero"
        : DialogueOverlay.OwnTalk() ? "own talk"
        : hero.controlReqlinquished ? "hero held"
        : Spectate.Watching ? "down"
        : Spectate.FightOnIn(gm.sceneName) ? "boss fight" : "";

    /// <summary>The main camera's view on the plane the NPCs stand on (z 0).</summary>
    private static View MyView() {
        var cam = GameCameras.SilentInstance != null ? GameCameras.SilentInstance.mainCamera : null;
        if (cam == null) return new View(0f, 0f, -1f, -1f);
        var depth = Mathf.Abs(cam.transform.position.z);
        var low = cam.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
        var high = cam.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
        return new View(low.x, low.y, high.x, high.y);
    }
}
