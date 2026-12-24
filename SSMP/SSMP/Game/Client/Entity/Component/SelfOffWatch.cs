using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>(coop, 0.7 hits, NOTES 2054) On a copy's object that holds a box, added at its first replayed switch-on:
/// when it last turned itself off (SwitchSkip). SSMP's own switch-offs run inside <see cref="BySsmp"/>, so they
/// clear it.</summary>
internal class SelfOffWatch : MonoBehaviour {
    private static int _ssmp;

    /// <summary>The copy's own off time, or NaN.</summary>
    public float OwnOffAt = float.NaN;

    /// <summary>Runs an SSMP switch-off: an object it turns off counts as off by SSMP.</summary>
    public static void BySsmp(System.Action off) {
        _ssmp++;
        try {
            off();
        } finally {
            _ssmp--;
        }
    }

    private void OnDisable() {
        OwnOffAt = SwitchSkip.OwnOffAt(OwnOffAt, _ssmp > 0, Time.unscaledTime);
        // print only (blast_skip and the proof sweep read them)
        if (_ssmp == 0) TurnOnPrint.Off("its own or a children snapshot (no replay, reset or take)", gameObject);
    }
}
