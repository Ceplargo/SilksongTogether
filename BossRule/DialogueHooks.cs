using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using QuestPlaymakerActions;
using TeamCherry.Localization;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (coop) The talker's side of a shared talk (2026-11-07): each page their game shows, as language keys, and
/// each quest they take or finish, sent to the other players. Only reads: the talker's game runs its talk as alone.
/// Hook points: NOTES 360, Task 2.
/// </summary>
internal static class DialogueHooks {
    /// <summary>Sends one message to the other players; null while not connected.</summary>
    public static Action<string>? Send;

    public static Func<string?>? Username;

    private static (string Sheet, string Key)? _pending;
    private static NPCControlBase? _npc;
    private static Fsm? _starting, _talks;  // the script whose talk is starting, and the one whose talk's box is open
    private static FsmStateAction? _picks;  // the script action now picking a clip at random
    private static (string Sheet, string Key) _text;
    private static int _talk, _page;
    private static string _voice = "", _clip = "";  // the table the line now starting was spoken from, and its clip

    public static void Apply(Harmony harmony) {
        var me = typeof(DialogueHooks);
        harmony.Patch(AccessTools.Method(typeof(DialogueBox), nameof(DialogueBox.StartConversation),
                [typeof(LocalisedString), typeof(NPCControlBase), typeof(bool), typeof(DialogueBox.DisplayOptions), typeof(Action)]),
            prefix: new HarmonyMethod(me, nameof(KeyedPrefix)));
        harmony.Patch(AccessTools.Method(typeof(RunDialogueBase), "StartDialogue"), prefix: new HarmonyMethod(me, nameof(FsmPrefix)));
        harmony.Patch(AccessTools.Method(typeof(DialogueBox), nameof(DialogueBox.StartConversation),
                [typeof(string), typeof(NPCControlBase), typeof(bool), typeof(DialogueBox.DisplayOptions), typeof(Action), typeof(Action)]),
            prefix: new HarmonyMethod(me, nameof(StartedPrefix)));
        harmony.Patch(AccessTools.Method(typeof(NPCControlBase), nameof(NPCControlBase.NewLineStarted)),
            prefix: new HarmonyMethod(me, nameof(LinePrefix)), postfix: new HarmonyMethod(me, nameof(LinePostfix)));
        harmony.Patch(AccessTools.Method(typeof(NPCSpeakingAudio), "PlayVoice",
                [typeof(RandomAudioClipTable), typeof(Vector3), typeof(AudioSource), typeof(NPCSpeakingAudio)]),
            postfix: new HarmonyMethod(me, nameof(VoicePostfix)));
        harmony.Patch(AccessTools.Method(typeof(DialogueBox), nameof(DialogueBox.EndConversation)),
            postfix: new HarmonyMethod(me, nameof(EndPostfix)));
        harmony.Patch(AccessTools.Method(typeof(FullQuestBase), nameof(FullQuestBase.BeginQuest)),
            prefix: new HarmonyMethod(me, nameof(BeginPrefix)), postfix: new HarmonyMethod(me, nameof(BeginPostfix)));
        harmony.Patch(AccessTools.Method(typeof(FullQuestBase), nameof(FullQuestBase.TryEndQuest)),
            postfix: new HarmonyMethod(me, nameof(EndQuestPostfix)));
        harmony.Patch(AccessTools.Method(typeof(QuestManager), nameof(QuestManager.ShowQuestUpdatedStandalone)),
            prefix: new HarmonyMethod(me, nameof(UpdatedPrefix)));
        harmony.Patch(AccessTools.Method(typeof(CollectableItem), nameof(CollectableItem.Collect)),
            prefix: new HarmonyMethod(me, nameof(CollectPrefix)), postfix: new HarmonyMethod(me, nameof(CollectPostfix)));
        harmony.Patch(AccessTools.Method(typeof(FullQuestBase), nameof(FullQuestBase.GetDescription)),
            postfix: new HarmonyMethod(me, nameof(DescriptionPostfix)));
        harmony.Patch(AccessTools.Method(typeof(CollectableItemPickup), "DoPickupAction"),
            postfix: new HarmonyMethod(me, nameof(PickupPostfix)));
        harmony.Patch(AccessTools.Method(typeof(SavedItemGet), nameof(FsmStateAction.OnEnter)),
            postfix: new HarmonyMethod(me, nameof(SavedItemPostfix)));
        harmony.Patch(AccessTools.Method(typeof(CollectableItemCollect), "DoAction"),
            postfix: new HarmonyMethod(me, nameof(CollectablePostfix)));
        harmony.Patch(AccessTools.Method(typeof(AudioPlayerOneShotSingle), "DoPlayRandomClip"),
            postfix: new HarmonyMethod(me, nameof(OneShotPostfix)));
        harmony.Patch(AccessTools.Method(typeof(PlayAudioEvent), "SpawnAudioEvent"),
            postfix: new HarmonyMethod(me, nameof(AudioEventPostfix)));
        foreach (var type in new[] { typeof(AudioPlayRandomVoiceFromTable), typeof(PlayRandomAudioClipTableV3), typeof(PlayAudioEventRandom) }) {
            harmony.Patch(AccessTools.Method(type, nameof(FsmStateAction.OnEnter)),
                prefix: new HarmonyMethod(me, nameof(PicksPrefix)), finalizer: new HarmonyMethod(me, nameof(PicksFinalizer)));
        }

        harmony.Patch(AccessTools.Method(typeof(RandomAudioClipTable), nameof(RandomAudioClipTable.ReportPlayed)),
            postfix: new HarmonyMethod(me, nameof(TablePostfix)));
        harmony.Patch(AccessTools.Method(typeof(AudioEventManager), nameof(AudioEventManager.TryPlayAudioClip),
                [typeof(AudioClip), typeof(AudioSource), typeof(Vector3)]),
            postfix: new HarmonyMethod(me, nameof(RandomPostfix)));
    }

    private static void OneShotPostfix(AudioPlayerOneShotSingle __instance) {
        if (__instance.spawnPoint.Value is { } at)
            TalkSounded(__instance, __instance.audioClip.Value as AudioClip, __instance.volume.Value, at.transform.position, at);
    }

    private static void AudioEventPostfix(PlayAudioEvent __instance, Vector3 position) =>
        TalkSounded(__instance, __instance.audioClip.Value as AudioClip, __instance.volume.Value, position,
            __instance.Fsm.GetOwnerDefaultTarget(__instance.spawnPoint));

    // a clip picked at random is known only as it plays: the action is kept while it runs
    private static void PicksPrefix(FsmStateAction __instance) => _picks = __instance;

    private static void PicksFinalizer() => _picks = null;

    /// <summary>A voice table's clip as it plays (RandomAudioClipTable.ReportPlayed): the Green Prince's at his cell door, the
    /// Flea Games host's last line.</summary>
    private static void TablePostfix(AudioClip clip, AudioSource spawnedAudioSource) {
        if (_picks is not { } action) return;
        var source = spawnedAudioSource;
        if (action is AudioPlayRandomVoiceFromTable voice && action.Fsm.GetOwnerDefaultTarget(voice.gameObject) is { } on) source = on.GetComponent<AudioSource>();
        if (source == null) return;
        TalkSounded(action, clip, source.volume, source.transform.position,
            action is PlayRandomAudioClipTableV3 table ? table.SpawnPoint.GetSafe(action) : source.gameObject, fromTable: true);
    }

    /// <summary>One of an action's own clips as it plays (PlayAudioEventRandom: Mr Mushroom's farewell).</summary>
    private static void RandomPostfix(AudioClip __0, Vector3 __2, bool __result) {
        if (__result && _picks is PlayAudioEventRandom action)
            TalkSounded(action, __0, action.volume.Value, __2, action.spawnPoint.GetSafe(action));
    }

    /// <summary>
    /// (0.7.1 sounds B; known-differences row 10) A sound an FSM plays in a state that runs a talk (the Wood Witch's roots
    /// as she speaks, Lace's voice at the Blasted Bridge), or between two pages of it: that script runs in the talker's game
    /// alone, so the clip goes out (TalkSound). Which ones: DialogueShare.TalkSoundGoes. An enemy's copy plays its own
    /// (Lace's first meeting, NOTES 2889).
    /// </summary>
    private static void TalkSounded(FsmStateAction action, AudioClip? clip, float volume, Vector3 at, GameObject? spawn, bool fromTable = false) {
        if (Send == null || clip == null || action.State is not { } state
            || action.Fsm.GameObject is not { } owner) return;
        var enemys = owner.GetComponentInParent<HealthManager>(true) != null;
        if (!DialogueShare.LaceLaughGoes(clip.name, Array.Exists(action.Fsm.States, s => Array.Exists(s.Actions, a => a is RunDialogueBase)), enemys)
            && !DialogueShare.TalkSoundGoes(Array.Exists(state.Actions, a => a is RunDialogueBase && a.Enabled),
                _npc != null && _talks == action.Fsm, enemys,
                spawn != null && HeroController.SilentInstance is { } hero && spawn.transform.IsChildOf(hero.transform), fromTable)) return;
        var scene = GameManager.SilentInstance != null ? GameManager.SilentInstance.sceneName : "";
        Debug.Log($"[BossRule] Talk sound sent: {clip.name} at {at.x:0.#}, {at.y:0.#} ({owner.name} {state.Name})");
        Share(DialogueShare.Encode(new TalkSound(scene, clip.name, volume, at.x, at.y)));
    }

    private static readonly AccessTools.FieldRef<CollectableItemPickup, PersistentBoolItem> PickupSaved =
        AccessTools.FieldRefAccess<CollectableItemPickup, PersistentBoolItem>("persistent");

    /// <summary>
    /// (0.4 World B) This game's hero took a rosary set from a saved world pickup (DoPickupAction's take): the other games
    /// pay their players one too (TakenNote, QuestRewards.Taken). The pickup itself is taken for everyone.
    /// </summary>
    private static void PickupPostfix(CollectableItemPickup __instance, bool __result) {
        if (!__result || Send == null || __instance.Item is not { } item ||
            !QuestRewards.PaysOthersPickup(item.name, PickupSaved(__instance) != null)) return;
        Taken(item.name, "a saved pickup");
    }

    /// <summary>
    /// (0.7.4) A talk's script gave this game's hero a rosary set (the Sprintmaster's first race): the other games pay
    /// their players one too, as for a pickup.
    /// </summary>
    private static void SavedItemPostfix(SavedItemGet __instance) => Given(__instance, __instance.Item.Value);

    private static void CollectablePostfix(CollectableItemCollect __instance, CollectableItem item) => Given(__instance, item);

    private static void Given(FsmStateAction action, UnityEngine.Object? item) {
        if (Send == null || item == null) return;
        var rewards = action.Fsm.States.SelectMany(s => s.Actions).OfType<QuestFsmAction>()
            .Select(a => (a.Quest?.Value as FullQuestBase)?.RewardItem?.name);
        if (!QuestRewards.PaysOthersScript(action.GetType().Name, item.name, rewards)) return;
        Taken(item.name, action.Owner != null ? action.Owner.name : "a script");
    }

    private static void Taken(string item, string from) {
        var scene = GameManager.SilentInstance != null ? GameManager.SilentInstance.sceneName : "";
        Debug.Log($"[BossRule] Taken sent: {item} from {from} in {scene}");
        Share(DialogueShare.Encode(new TakenNote(Username?.Invoke() ?? "", item, scene)));
    }

    /// <summary>SSMP's DeliveryCarrier.Carrier(questName): who carries a delivery, or null (not a delivery, or no one).</summary>
    private static readonly System.Reflection.MethodInfo? CarrierOf = typeof(SSMP.Api.Client.ClientAddon).Assembly
        .GetType("SSMP.Game.Client.Save.DeliveryCarrier")?.GetMethod("Carrier",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

    /// <summary>
    /// (0.3.22, rule A4) A delivery's quest book entry in a game that does not carry it names the player who does.
    /// </summary>
    private static void DescriptionPostfix(FullQuestBase __instance, BasicQuestBase.ReadSource readSource, ref string __result) {
        if (readSource != BasicQuestBase.ReadSource.Inventory || CarrierOf == null) return;
        if (CarrierOf.Invoke(null, [__instance.name]) is string carrier && Username?.Invoke() is { } me && carrier != me) {
            __result = DialogueShare.CarriedBy(__result, carrier);
        }
    }

    private static void CollectPrefix(CollectableItem __instance, out int __state) => __state = __instance.CollectedAmount;

    /// <summary>
    /// (coop, 0.3.21) This game's hero found an item a wish counts (CollectableItem.Collect: a pickup taken, the Rock
    /// Rollers wish's Rock Roller Item): the other players see it as the game shows it here when the finder is in their
    /// view, else as a chat line (FoundNote; 2026-11-10).
    /// </summary>
    private static void CollectPostfix(CollectableItem __instance, int __state) {
        if (Send == null || __instance.CollectedAmount <= __state || HeroController.SilentInstance is not { } hero ||
            GameManager.SilentInstance is not { } gm) return;
        foreach (var quest in QuestManager.GetActiveQuests()) {
            foreach (var (target, count) in quest.TargetsAndCounters) {
                if (target.Counter != __instance) continue;
                var at = hero.transform.position;
                var note = new FoundNote(Username?.Invoke() ?? "", __instance.name, quest.name, count, target.Count,
                    __instance.CollectedAmount, gm.sceneName, at.x, at.y);
                Debug.Log($"[BossRule] Find sent: {__instance.name} for {quest.name} {count}/{target.Count} in {gm.sceneName}");
                Share(DialogueShare.Encode(note));
                return;
            }
        }
    }

    /// <summary>The one send of a page or a quest note (a check's twin skips it).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Share(string body) => Send?.Invoke(body);

    private static void KeyedPrefix(LocalisedString text) => _pending = (text.Sheet, text.Key);

    private static void FsmPrefix(RunDialogueBase __instance) {
        _starting = __instance.Fsm;
        var t = Traverse.Create(__instance);
        if (t.Field("CustomText").FieldExists() && t.Field("CustomText").GetValue<FsmString>() is { IsNone: false }) {
            _pending = null;  // the game's own words: StartedPostfix sends them as they are
            return;
        }

        _pending = (t.Field("Sheet").GetValue<FsmString>()?.Value ?? "", t.Field("Key").GetValue<FsmString>()?.Value ?? "");
    }

    // A prefix: StartConversation starts the box's coroutine at once, and with the box still open from the last talk its
    // first line starts inside the call (DialogueBox.RunDialogue), so the new talk is counted before it (run
    // 2026-11-07_214611-pair5: the next talk's first line went out as the last talk's page 1).
    private static void StartedPrefix(string text, NPCControlBase instigator) {
        var (pending, starting) = (_pending, _starting);
        _pending = null;
        _starting = null;
        // DialogueBox runs nothing without its box or an instigator (StartConversation, RunDialogue)
        if (instigator == null || Traverse.Create(typeof(DialogueBox)).Field("_instance").GetValue<DialogueBox>() == null) return;
        _talk++;
        _page = 0;
        _npc = instigator;
        _talks = starting;
        _text = pending is { Key: not "" } keyed ? keyed : ("", text);
    }

    /// <summary>
    /// (0.7.1 sounds B) After a line is spoken (NPCSpeakingAudio.PlayVoice, inside NewLineStarted): the NPC's table's name
    /// and the clip, of the NPC's or (no runner) of the hero's voice, go out with the line's page. A talk can change the table (RunDialogueV4), which another game's NPC doesn't. Not
    /// one the greeting sends itself (Shakra's, GreetingFollow).
    /// </summary>
    public static void VoicePostfix(RandomAudioClipTable audioTable, NPCSpeakingAudio runner) {
        if (audioTable == null || runner != null && GreetingFollow.SendsVoice(runner)) return;
        if (runner != null) _voice = audioTable.name;
        _clip = VoiceClip.Played(audioTable, runner);
    }

    private static void LinePrefix() => _voice = _clip = "";

    private static void LinePostfix(NPCControlBase __instance, DialogueBox.DialogueLine line) {
        if (__instance != _npc || Send == null) return;
        var pos = __instance.transform.position;
        var page = new DialoguePage(Username?.Invoke() ?? "", _talk, _page++, "Titles", line.IsPlayer ? "" : TitleKey(__instance, line.Event),
            _text.Sheet, _text.Key, GameManager.instance.sceneName, pos.x, pos.y, _voice, _clip);
        Debug.Log($"[BossRule] Dialogue sent: talk {page.Talk} page {page.Page} {page.TextSheet}/{page.TextKey} speaker {page.SpeakerKey} voice {page.Voice} clip {page.Clip}");
        DialogueOverlay.Sent($"{page.Talker}|{page.Talk}|{page.Page}|{page.TextSheet}/{page.TextKey}");
        Share(DialogueShare.Encode(page));
    }

    /// <summary>The talk's box closes (its end, an FSM's EndDialogue, or a room change cutting it short).</summary>
    private static void EndPostfix() {
        if (_npc == null) return;
        _npc = null;
        _talks = null;
        if (Send == null) return;
        Debug.Log($"[BossRule] Dialogue sent: talk {_talk} ended");
        DialogueOverlay.Sent($"{Username?.Invoke()}|{_talk}|end");
        Share(DialogueShare.Encode(new DialoguePage(Username?.Invoke() ?? "", _talk, DialogueShare.EndPage, "", "", "", "",
            GameManager.instance.sceneName, 0f, 0f)));
    }

    /// <summary>
    /// (0.7.2) A quest both games' own scripts take at once (Citadel Investigate, both players through the Last Judge's
    /// gate) shows once: another player's that came first stands for this game's own popup. A full prompt always shows:
    /// the talk behind it waits for its end.
    /// </summary>
    private static void BeginPrefix(FullQuestBase __instance, ref bool showPrompt, out bool __state) {
        __state = __instance.IsAccepted && !__instance.IsCompleted;
        if (showPrompt && !Updates.Shows(QuestUpdates.Change(__instance.name, done: false), theirs: false, Time.unscaledTime) &&
            __instance is MainQuest) showPrompt = false;
    }

    private static void BeginPostfix(FullQuestBase __instance, bool __state) {
        if (!__state && __instance.IsAccepted && !__instance.IsCompleted) Quest(__instance, false);
    }

    private static void EndQuestPostfix(FullQuestBase __instance, bool __result) {
        if (!__result) return;
        QuestRewards.HandedIn(__instance.name);
        Updates.Shows(QuestUpdates.Change(__instance.name, done: true), theirs: false, Time.unscaledTime);
        Quest(__instance, true);
    }

    /// <summary>Which wishes' progress, taking and finish showed here lately (<see cref="QuestUpdates"/>).</summary>
    public static QuestUpdates Updates = new();

    /// <summary>Set while this game shows another player's progress: that is neither sent back nor this game's own.</summary>
    public static bool ShowsTheirs;

    /// <summary>
    /// (0.7.1) This game shows a wish's progress that no item names: a kill the wish counts, a story flag (a flea saved),
    /// a melody learned. The other players see it as a quest taken or finished (QuestNote; 2026-11-10). Left
    /// out here when another player's note of the same event came first. The game's own test for a part of a main quest.
    /// </summary>
    private static bool UpdatedPrefix(BasicQuestBase quest) {
        if (ShowsTheirs || Send == null || quest is SubQuest part && !part.CanShowUpdated(isStandalone: true)) return true;
        if (!Updates.Shows(quest.name, theirs: false, Time.unscaledTime)) return false;
        Quest(quest, false, progress: true);
        return true;
    }

    private static void Quest(BasicQuestBase quest, bool done, bool progress = false) {
        if (Send == null) return;
        var what = progress ? "moved on" : done ? "finished" : "taken";
        Debug.Log($"[BossRule] Quest sent: {quest.name} {what}");
        DialogueOverlay.Sent($"{Username?.Invoke()}|quest|{quest.name}|{what}");
        var at = HeroController.SilentInstance != null ? HeroController.SilentInstance.transform.position : Vector3.zero;
        var scene = GameManager.SilentInstance != null ? GameManager.SilentInstance.sceneName : "";
        Share(DialogueShare.Encode(new QuestNote(Username?.Invoke() ?? "", quest.name, done, scene, at.x, at.y, progress)));
    }

    /// <summary>
    /// The speaker's name key in the Titles sheet: the NPC's NpcDialogueTitle title for this line's speaker event, picked
    /// as NpcDialogueTitle.Show picks it, then "_MAIN" as the Area Title looks it up; "" for an NPC with no title.
    /// </summary>
    private static string TitleKey(NPCControlBase npc, string speakerEvent) {
        var title = npc.GetComponent<NpcDialogueTitle>();
        if (title == null) {
            foreach (var t in UnityEngine.Object.FindObjectsByType<NpcDialogueTitle>(FindObjectsSortMode.None)) {
                if (Array.IndexOf(Traverse.Create(t).Field("npcControls").GetValue<NPCControlBase[]>() ?? [], npc) >= 0) {
                    title = t;
                    break;
                }
            }
        }

        if (title == null || Traverse.Create(title).Field("titles").GetValue() is not Array titles) return "";
        string? chosen = null;
        foreach (var entry in titles) {
            var t = Traverse.Create(entry);
            if (chosen == null || t.Field("SpeakerEvent").GetValue<string>() == speakerEvent) chosen = t.Field("Title").GetValue<string>();
        }

        return string.IsNullOrEmpty(chosen) ? "" : chosen + "_MAIN";
    }
}
