using HarmonyLib;
using TMProOld;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.2) Reviving's one line on screen, in the game's own prompt (the "Rest" over a bench): over a downed friend, or
/// low in the middle for the player who is down. Show each frame it is wanted; it goes on the first frame it is not.
/// </summary>
internal static class ReviveSign {
    private static PromptMarker? _marker;
    private static TMP_Text? _label;
    private static Transform? _over;
    private static int _shown;

    /// <summary>For the checks: the words on screen now, "" for none.</summary>
    public static string Text => _marker != null && _marker.IsVisible && _label != null ? _label.text : "";

    public static void Show(Transform? over, string text) {
        _shown = Time.frameCount;
        if (_marker != null && (_over != over || !_marker.IsVisible)) Hide();
        if (_marker == null) {
            var manager = Object.FindAnyObjectByType<InteractManager>();
            var prefab = manager == null ? null : Traverse.Create(manager).Field("interactPromptPrefab").GetValue<PromptMarker>();
            if (prefab == null) return;
            _marker = prefab.Spawn();
            _label = Traverse.Create(_marker).Field("label").GetValue<TMP_Text>();
            if (_label != null) _label.enableWordWrapping = false;  // the game's own labels are one word
            _over = over;
            _marker.SetOwner(over != null ? over.gameObject : GameCameras.instance.gameObject);
            _marker.SetFollowing(over, new Vector3(0f, 3.4f, 0f));
            _marker.Show();
        }

        if (_label != null && _label.text != text) _label.text = text;
        if (over != null) return;
        var at = GameCameras.instance.hudCamera.ViewportToWorldPoint(new Vector3(0.5f, 0.2f, 0f));
        _marker.transform.position = new Vector3(at.x, at.y, 0f);
    }

    /// <summary>Once a frame, after every Show.</summary>
    public static void Tick() {
        if (_marker != null && _shown != Time.frameCount) Hide();
    }

    private static void Hide() {
        if (_marker != null && _marker.gameObject.activeSelf) _marker.Hide();
        _marker = null;
        _label = null;
    }
}
