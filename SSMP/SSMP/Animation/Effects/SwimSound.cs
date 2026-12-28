using SSMP.Util;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7.3) On another player's copy (PlayerManager's player prefab): her swimming is heard. The game's own hero has
/// two loops, a stroke and a sprint, silent until she moves in the water, and a sound as a sprint starts; the copy had her
/// clips alone. The copy's loops are this game's own hero's, faded as HeroWaterController does, by the clip it shows.
/// </summary>
internal class SwimSound : MonoBehaviour {
    private tk2dSpriteAnimator? _animator;
    private AudioSource? _stroke;
    private AudioSource? _sprint;
    private SwimStrokes.Loop _was;

    private void Update() {
        if (_animator == null && !TryGetComponent(out _animator)) return;
        var now = SwimStrokes.Of(_animator!.CurrentClip?.name);
        if (now == SwimStrokes.Loop.None && _stroke == null) return;  // not in the water since this copy came
        var water = HeroController.SilentInstance != null ? HeroController.SilentInstance.WaterCtrl : null;
        if (water == null) return;
        if (_stroke == null || _sprint == null) {
            _stroke = Made(water.normalSwimAudio, _stroke);
            _sprint = Made(water.fastSwimAudio, _sprint);
        }

        if (now == SwimStrokes.Loop.Sprint && _was != now) {
            _stroke.volume = 0f;
            _sprint.volume = 1f;
            if (water.fastSwimStart != null) _sprint.PlayOneShot(water.fastSwimStart);
        }

        _was = now;
        Fade(_stroke, now == SwimStrokes.Loop.Stroke, water.swimAudioLerpSpeed);
        Fade(_sprint, now == SwimStrokes.Loop.Sprint, water.swimAudioLerpSpeed);
    }

    private AudioSource Made(AudioSource original, AudioSource? made) {
        if (made != null) return made;
        made = AudioUtil.HeardFrom(original, gameObject);
        made.volume = 0f;
        return made;
    }

    private static void Fade(AudioSource loop, bool on, float speed) {
        loop.volume = Mathf.Lerp(loop.volume, on ? 1f : 0f, speed * Time.deltaTime);
        if (on && !loop.isPlaying) loop.Play();
        else if (!on && loop.isPlaying && loop.volume < 0.01f) loop.Stop();
    }

    /// <summary>The copies are pooled: one used again comes back silent.</summary>
    private void OnDisable() {
        _was = SwimStrokes.Loop.None;
        foreach (var loop in new[] { _stroke, _sprint }) {
            if (loop == null) continue;
            loop.Stop();
            loop.volume = 0f;
        }
    }
}
