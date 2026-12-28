using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3648) The pirates leave the Sea of Sorrow's town (Bay_01) in every game in it. Their submarines dive, the
/// light after the assault comes up and the townsfolk stop hiding on events only the beaten captain's farewell sends. A
/// player who came in while he knelt never has that scene, so all of it, and the assault's music, stayed until they next
/// entered. The assault is loaded only while it is not saved as over, so a game that has it loaded once the shared save says
/// it is over sends the same events itself.
/// </summary>
internal static class TownFarewell {
    private const string Assault = "Bay_01_boss", Submarine = "Pirate_Sub_midsize", Hermit = "Hermit Man";
    private const float LookEvery = 0.5f, Own = 1f;  // seconds for this game's own farewell, if it has one, to send them first

    private static float _next, _since = -1f;
    private static bool _looked;  // once per assault

    /// <summary>The switch trips+pirates turns off (a skipped bool method returns false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    /// <summary>Once per frame while connected.</summary>
    public static void Tick() {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + LookEvery;
        if (PlayerData.instance is not { defeatedBayTownAssault: true } || !SceneManager.GetSceneByName(Assault).isLoaded) {
            _since = -1f;
            _looked = false;
            return;
        }

        if (_since < 0f) _since = Time.unscaledTime;
        if (_looked || Time.unscaledTime - _since < Own || !Follows()) return;
        _looked = true;
        var fsms = Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None);
        if (!fsms.Any(f => f.FsmName == "Depart" && f.name.StartsWith(Submarine) && f.ActiveStateName == "Idle")) return;
        // he hears PIRATES DEPART only once the battle has begun
        foreach (var hermit in fsms.Where(f => f.name == Hermit && f.ActiveStateName.StartsWith("Assault"))) hermit.SendEvent("BATTLE START");
        EventRegister.SendEvent("SUBS DEPART");
        EventRegister.SendEvent("PIRATES DEPART");
        // the cue the captain's end plays; loaded with the assault, which names it
        if (Resources.FindObjectsOfTypeAll<MusicCue>().FirstOrDefault(c => c.name == "None") is { } none)
            GameManager.instance.AudioManager.ApplyMusicCue(none, 0f, 0f, applySnapshot: false);
        Debug.Log("[BossRule] The pirates leave the town here too: their captain left it in another game");
    }
}
