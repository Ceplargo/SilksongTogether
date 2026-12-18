using System.Collections.Generic;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.7) A body's clip goes in an unreliable entity update, and a lost packet lost it for good: under 1 % loss
/// the friend's game never played the Beastfly's Charge Antic (653 ms) or Moorwing's Antic Screech (673 ms), 31 of 31
/// such clips with a dropped packet just after them (NOTES 1460). Each clip is now written, with its number, in
/// <see cref="Sends"/> sends in a row; the copy plays only a newer number (EntityParenting.PlaysClip), so a repeat never
/// restarts it. A newer clip of the same body replaces an older one still repeating. Not thread-safe: the update
/// managers call it under their packet lock.
/// </summary>
internal sealed class AnimationRepeats {
    /// <summary>How many sends in a row carry each clip: the first and two repeats (17 ms apart at the high send rate).</summary>
    public const int Sends = 3;

    /// <summary>A body's clip to write.</summary>
    public readonly record struct Clip(ushort Id, byte AnimationId, byte WrapMode, uint Epoch, ushort Order);

    private readonly Dictionary<ushort, (Clip clip, int left)> _pending = new();
    private readonly List<ushort> _done = [];

    /// <summary>A body's new clip, to go in the next <see cref="Sends"/> sends. A repeat of the clip already pending
    /// (the server's relay gets the scene host's repeats) changes nothing.</summary>
    public void Note(Clip clip) {
        if (_pending.TryGetValue(clip.Id, out var pending) && pending.clip == clip) return;
        _pending[clip.Id] = (clip, RepeatsClips() ? Sends : 1);
    }

    /// <summary>Not inlined: the clip_lost check's twin skips it, which gives false: each clip goes in one send, as
    /// before C7, so a lost one stays lost.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool RepeatsClips() => true;

    /// <summary>Drops every pending clip: entity ids are a room's own, so another room's clip would go to its body of
    /// that id (the player leaving or entering a room).</summary>
    public void Clear() => _pending.Clear();

    /// <summary>Called once per send: the clips this send carries; each one counts one send.</summary>
    public IEnumerable<Clip> Due() {
        _done.Clear();
        var due = new List<Clip>(_pending.Count);
        foreach (var (id, (clip, left)) in _pending) {
            due.Add(clip);
            if (left <= 1) _done.Add(id);
        }

        foreach (var clip in due) {
            if (_done.Contains(clip.Id)) _pending.Remove(clip.Id);
            else _pending[clip.Id] = (clip, _pending[clip.Id].left - 1);
        }

        return due;
    }
}
