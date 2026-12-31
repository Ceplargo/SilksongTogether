using System;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends, NOTES 4257) A ghost plays no story scene, so the music that one starts or stops never
/// reached it: a Silk Heart's memory was silent, and the Bell Beast's ride kept the room before's. The same memory opens the
/// dark round the hero who wakes there and hides the masks: the ghost's room stayed black. While anyone is dead for good,
/// each living player's game tells which cue it plays and how those two are, and a ghost's takes the watched friend's.
/// </summary>
internal static class GhostMusic {
    private static readonly MusicWords Words = new();
    private static MusicCue? _cue;
    private static string _name = "";
    private static ushort _word;

    public static Action<MusicWord>? Send;

    /// <summary>Whether a ghost takes its friend's music, open dark and masks. Not inlined: a twin switches it off (then false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Hears() => true;

    public static void Told(MusicWord word) => Words.Told(word.Player, word.Cue, word.Word, word.Wide, word.Masks);

    public static void SceneChanged() => Words.NewRoom();

    public static void Reset() => Words.Reset();

    /// <summary>Whether the ring of dark round the hero is as wide as in a lit room (the game's 5.5; 1.8 to 3 in the dark).</summary>
    private static bool Open(HeroController hero) => hero.vignetteFSM.FsmVariables.GetFsmVector3("Idle Scale").Value.x > 5f;

    /// <summary>Every frame of a session. Nobody dead for good: nothing is sent and nothing played.</summary>
    public static void Tick() {
        if (!Ghosts.Here && !Ghosts.Any || GameManager.SilentInstance is not { } gm || gm.AudioManager is not { } audio ||
            HeroController.SilentInstance is not { } hero || GameCameras.SilentInstance is not { } cameras) return;
        var cue = audio.CurrentMusicCue;
        if (!ReferenceEquals(cue, _cue)) (_cue, _name) = (cue, cue != null ? cue.name : "");  // a name is a new string each time
        var masks = HudCanvas.IsVisible || PlayerData.instance.isInventoryOpen;  // a player's own menu is not the other's
        if (!Ghosts.Here) {
            var wide = Open(hero) && DarknessRegion.GetDarknessLevel() > 0;
            if (Words.Say(_name, Ghosts.Words, wide, masks) is { } say)
                Send?.Invoke(new MusicWord { Cue = say, Wide = wide, Masks = masks, Word = ++_word });
            return;
        }

        if (Ghosts.Watched is not { } friend || gm.GameState != GlobalEnums.GameState.PLAYING || gm.IsInSceneTransition ||
            Ghosts.WatchedObject == null || !Hears()) return;
        if (Words.Opens(friend, Open(hero), Time.unscaledTime)) {
            hero.vignetteFSM.SendEvent("VIGNETTE OPEN SLOW");
            Debug.Log($"[BossRule] The ghost's dark opens as {Ghosts.WatchedName}'s");
        }

        if (Words.TurnsMasks(friend, masks, Time.unscaledTime)) {
            if (masks) cameras.HUDOut();
            else cameras.HUDIn();
            Debug.Log($"[BossRule] The ghost's masks go as {Ghosts.WatchedName}'s");
        }

        if (Words.Take(friend, _name, gm.sceneName, Time.unscaledTime) is not { } take) return;
        if (take == "") {
            audio.StopAndClearMusic();
        } else if (Resources.FindObjectsOfTypeAll<MusicCue>().FirstOrDefault(c => c.name == take) is { } found) {
            audio.ApplyMusicCue(found, 0f, 0f, applySnapshot: false);
        } else {
            Debug.LogWarning($"[BossRule] The ghost's room {gm.sceneName} has no music {take}");
            return;
        }

        Debug.Log($"[BossRule] The ghost takes {Ghosts.WatchedName}'s music: {(take == "" ? "none" : take)}, was {(_name == "" ? "none" : _name)}");
    }
}
