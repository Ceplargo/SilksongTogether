using UnityEngine;
using UnityEngine.SceneManagement;

namespace SSMP.Ui;

/// <summary>
/// (coop) On the main menu, why there is no co-op of ours: the original SSMP is installed beside Silksong Together, and
/// only one of the two can run. Added only then (SSMPPlugin).
/// </summary>
internal class OriginalSsmpNotice : MonoBehaviour {
    /// <summary>The original's plugin id.</summary>
    internal const string Id = "ssmp";

    /// <summary>Where its file is.</summary>
    internal string Location = "";

    private GUIStyle? _style;

    private void OnGUI() {
        if (SceneManager.GetActiveScene().name != "Menu_Title") return;
        _style ??= new GUIStyle(GUI.skin.box) { fontSize = 22, wordWrap = true, alignment = TextAnchor.MiddleCenter };
        GUI.matrix = Matrix4x4.Scale(Vector3.one * (Screen.height / 1080f));
        var width = 1080f * Screen.width / Screen.height;
        GUI.Box(new Rect(width / 2 - 500, 30, 1000, 150),
            "Silksong Together is off: another SSMP is installed too, and only one of them can run.\n"
            + $"To play Silksong Together, close the game, delete this file and start again:\n{Location}", _style);
    }
}
