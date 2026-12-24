using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 sounds B) The clip a voice line played: each game picks one at random from the line's table, so the talker's
/// game sends the name of its own and the other games play that one (NOTES 2892).
/// </summary>
internal static class VoiceClip {
    private static readonly AccessTools.FieldRef<RandomAudioClipTable, AudioClip> Last =
        AccessTools.FieldRefAccess<RandomAudioClipTable, AudioClip>("previousClip");
    private static readonly AccessTools.FieldRef<NPCSpeakingAudio, Dictionary<string, AudioClip>> Spoken =
        AccessTools.FieldRefAccess<NPCSpeakingAudio, Dictionary<string, AudioClip>>("spokenRecord");
    private static readonly AccessTools.FieldRef<NPCSpeakingAudio, DialogueBox.DialogueLine> Line =
        AccessTools.FieldRefAccess<NPCSpeakingAudio, DialogueBox.DialogueLine>("lastDialogueLine");
    private static readonly System.Reflection.FieldInfo Clips = AccessTools.Field(typeof(RandomAudioClipTable), "clips");

    private static string _wanted = "";

    public static void Apply(Harmony harmony) => harmony.Patch(AccessTools.Method(typeof(RandomAudioClipTable), "SelectRandomClip"),
        prefix: new HarmonyMethod(typeof(VoiceClip), nameof(PickPrefix)));

    /// <summary>After NPCSpeakingAudio.PlayVoice: the clip's name. An NPC says a line it has said before with the same clip
    /// again, without a new pick.</summary>
    public static string Played(RandomAudioClipTable table, NPCSpeakingAudio? runner) {
        var again = runner != null && Line(runner).Text is { Length: > 0 } text && Spoken(runner) is { } spoken
                    && spoken.TryGetValue(text, out var said) ? said : null;
        var clip = again != null ? again : Last(table);
        return clip != null ? clip.name : "";
    }

    /// <summary>Another game's line here, with its clip; the game's own pick when the table has no clip of that name.</summary>
    public static void Play(RandomAudioClipTable table, string clip, Vector3 at) {
        _wanted = PlaysSame() ? clip : "";
        try {
            NPCSpeakingAudio.PlayVoice(table, at);
        } finally {
            _wanted = "";
        }
    }

    public static AudioClip? Find(RandomAudioClipTable table, string clip) =>
        (Clips.GetValue(table) as Array)?.Cast<Probability.ProbabilityBase<AudioClip>>().Select(c => c.Item).FirstOrDefault(c => c != null && c.name == clip);

    /// <summary>The switch shared_dialogue's clip twin skips: each game picks its own clip, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PlaysSame() => true;

    private static bool PickPrefix(RandomAudioClipTable __instance, ref AudioClip? __result) {
        if (_wanted == "") return true;
        var found = Find(__instance, _wanted);
        if (found == null) return true;
        __result = found;
        return false;
    }
}
