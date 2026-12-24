using System.Collections.Generic;
using SSMP.Game.Client;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.7 looks, C10) A caught hero's thread sphere went in one unreliable PlayerUpdate, and a lost packet lost it
/// for good: at lag 50 (1% loss) the friend's game showed 4 of the Phantom's 5 Stabbing spheres, one datagram toward it
/// dropped just after the host's (2026-12-08_144705-sweep). Each sphere, numbered by its game (CatchSpheres.Info), now
/// goes in <see cref="Sends"/> sends in a row; the copy shows each number once (CatchSpheres.Seen). Unlike a body's clip
/// (AnimationRepeats) a newer sphere never replaces one still repeating: each is its own. Not thread-safe: the update
/// manager calls it under its packet lock.
/// </summary>
internal sealed class SphereRepeats {
    /// <summary>How many sends in a row carry each sphere: the first and two repeats.</summary>
    public const int Sends = 3;

    private readonly List<(byte[] info, int left)> _pending = [];

    /// <summary>A new sphere's effect info, to go in the next <see cref="Sends"/> sends.</summary>
    public void Note(byte[] info) => _pending.Add((info, CatchSpheres.RepeatsSpheres() ? Sends : 1));

    /// <summary>Drops the spheres still to be repeated (the player leaving or entering a room).</summary>
    public void Clear() => _pending.Clear();

    /// <summary>Called once per send: the spheres this send carries; each one counts one send.</summary>
    public List<byte[]> Due() {
        var due = new List<byte[]>(_pending.Count);
        for (var i = _pending.Count - 1; i >= 0; i--) {
            var (info, left) = _pending[i];
            due.Insert(0, info);
            if (left <= 1) _pending.RemoveAt(i);
            else _pending[i] = (info, left - 1);
        }

        return due;
    }
}
